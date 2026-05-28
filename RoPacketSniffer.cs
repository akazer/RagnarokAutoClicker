using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using SharpPcap;
using SharpPcap.LibPcap;
using PacketDotNet;

namespace RagnarokAutoClicker;

// Captures Ragnarok Online TCP traffic to extract player stats, HP/SP, and buffs
// without touching the game process — completely invisible to GameGuard.
//
// Requires Npcap: https://npcap.com
//
// ── Server → Client packets handled ─────────────────────────────────────────
//
//  ZC_PAR_CHANGE  0x00B0  (8 bytes)  — per-stat updates
//    [pkt:2][varId:2][value:4]
//    varId: SP_HP=5, SP_MAXHP=6, SP_SP=7, SP_MAXSP=8,
//           SP_BASE_LEVEL=11, SP_SKILL_POINT=12,
//           SP_STR=13..SP_LUK=18
//
//  ZC_STATUS  0x00BD  (44 bytes)  — full stat snapshot (sent on login)
//    [pkt:2][statusPts:2][str:1][str+:1][agi:1][agi+:1][vit:1][vit+:1]
//    [int:1][int+:1][dex:1][dex+:1][luk:1][luk+:1][atk:2]...[aspd+:2]
//
//  ZC_MSG_STATE_CHANGE   0x0196  (9 bytes)   — buff start/end, no timer
//  ZC_MSG_STATE_CHANGE2  0x043F  (25 bytes)  — buff start with remain time
//  ZC_MSG_STATE_CHANGE3  0x0983  (29 bytes)  — buff start with total+remain time
//    [pkt:2][efst:2][entityId:4][flag:1][...timing...]
//    flag=1 → buff applied, flag=0 → buff removed
//
// All packet IDs may be obfuscated by ROLatam. Auto-discovery runs until the
// real ID is found; check macro_log.txt for DISCOVER lines.
internal sealed class RoPacketSniffer : IDisposable
{
    // ── rAthena _sp enum varIDs ───────────────────────────────────────────────
    private const ushort SP_HP          = 5;
    private const ushort SP_MAXHP       = 6;
    private const ushort SP_SP          = 7;
    private const ushort SP_MAXSP       = 8;
    private const ushort SP_BASE_LEVEL  = 11;
    private const ushort SP_SKILL_POINT = 12;
    private const ushort SP_STR         = 13;
    private const ushort SP_AGI         = 14;
    private const ushort SP_VIT         = 15;
    private const ushort SP_INT         = 16;
    private const ushort SP_DEX         = 17;
    private const ushort SP_LUK         = 18;

    // ── Configurable / overridable packet IDs ─────────────────────────────────
    // Change these if the server uses non-standard IDs that can't be auto-discovered.
    public ushort PacketIdLongParChange { get; set; } = 0x0141; // ZC_LONGPAR_CHANGE fallback
    public ushort PacketIdStateChange9  { get; set; } = 0x0196; // ZC_MSG_STATE_CHANGE  (9 bytes)
    public ushort PacketIdStateChange25 { get; set; } = 0x043F; // ZC_MSG_STATE_CHANGE2 (25 bytes)
    public ushort PacketIdStateChange29 { get; set; } = 0x0983; // ZC_MSG_STATE_CHANGE3 (29 bytes)

    // ── Auto-discovered packet IDs (obfuscation) ──────────────────────────────
    public ushort DiscoveredPacketId    { get; private set; } // ZC_PAR_CHANGE (legacy name kept for compat)
    public ushort DiscoveredStatusId    { get; private set; } // ZC_STATUS (44 bytes)

    // ── HP / SP ───────────────────────────────────────────────────────────────
    public int? Hp    { get; private set; }
    public int? MaxHp { get; private set; }
    public int? Sp    { get; private set; }
    public int? MaxSp { get; private set; }

    // ── Stats ─────────────────────────────────────────────────────────────────
    public int? BaseLevel   { get; private set; }
    public int? SkillPoints { get; private set; }
    public int? Str { get; private set; }
    public int? Agi { get; private set; }
    public int? Vit { get; private set; }
    public int? Int { get; private set; }
    public int? Dex { get; private set; }
    public int? Luk { get; private set; }

    // ── Buffs: efst_type → remaining ms (-1 = active, no timer info) ─────────
    private readonly Dictionary<int, int> _activeBuffs = new();
    public IReadOnlyDictionary<int, int> ActiveBuffs => _activeBuffs;

    public bool IsRunning => _device != null;

    // Pre-populate MaxHp from a cached value so HpUpdated fires on the first HP
    // packet even when the server hasn't sent MaxHp yet this session.
    public void SeedMaxHp(int maxHp)
    {
        if (!MaxHp.HasValue && maxHp > 0) MaxHp = maxHp;
    }

    // ── Events ────────────────────────────────────────────────────────────────
    public event Action<int, int>?  HpUpdated;              // (hp, maxHp)
    public event Action<int, bool>? BuffChanged;            // (efstType, isActive)

    // ── Private state ─────────────────────────────────────────────────────────
    private ICaptureDevice?                     _device;
    private HashSet<int>                        _localPorts = [];
    private readonly Dictionary<string, byte[]> _streamBufs = new();
    private readonly object                     _lock       = new();
    private string                              _processName = "";
    private int                                 _specificPid;
    private System.Threading.Timer?             _reconnectTimer;

    // Returns null on success, or an error string.
    // specificPid = 0 → pick the first matching process by name.
    public string? Start(string processName, int specificPid = 0)
    {
        _processName = processName;
        _specificPid = specificPid;
        try
        {
            var conns = FindGameConnections(processName, specificPid);
            if (conns.Count == 0)
                return specificPid != 0
                    ? $"No game TCP connections for PID {specificPid} — log in to a map first"
                    : $"No game TCP connections for '{processName}' — log in to a map first";

            string? err = OpenCapture(conns);
            if (err != null) return err;

            _reconnectTimer = new System.Threading.Timer(_ => CheckReconnect(), null, 5000, 5000);
            return null;
        }
        catch (DllNotFoundException ex)
        {
            Logger.Log($"Sniffer: DLL not found — {ex.Message}");
            return "Npcap not found — install it from https://npcap.com then restart the app";
        }
        catch (Exception ex)
        {
            Logger.Log($"Sniffer.Start error: {ex}");
            return $"Sniffer error: {ex.Message}";
        }
    }

    private string? OpenCapture(List<GameConn> conns)
    {
        _localPorts = conns.Select(c => c.localPort).ToHashSet();

        Logger.Log($"Sniffer: {_processName} — {conns.Count} game connection(s)");
        foreach (var c in conns)
            Logger.Log($"  {c.localIp}:{c.localPort} ↔ {c.remoteIp}:{c.remotePort}");

        string portFilter = string.Join(" or ", _localPorts.Select(p => $"port {p}"));
        string bpf        = $"tcp and ({portFilter})";

        var dev = FindDevice(conns[0].localIp);
        if (dev == null) return "Could not find a suitable network adapter — check Npcap is installed";

        if (_device != null)
        {
            try { _device.StopCapture(); } catch { }
            try { _device.Close();       } catch { }
        }
        dev.Open(DeviceModes.Promiscuous, 100);
        dev.Filter = bpf;
        dev.OnPacketArrival += OnPacket;
        dev.StartCapture();
        _device = dev;

        lock (_lock)
        {
            _streamBufs.Clear();
            Hp = MaxHp = Sp = MaxSp = null;
            BaseLevel = SkillPoints = Str = Agi = Vit = Int = Dex = Luk = null;
            _activeBuffs.Clear();
            DiscoveredPacketId = 0;
            DiscoveredStatusId = 0;
        }

        Logger.Log($"Sniffer: capturing on '{dev.Name}'  bpf='{bpf}'");
        return null;
    }

    private void CheckReconnect()
    {
        try
        {
            var conns    = FindGameConnections(_processName, _specificPid);
            var newPorts = conns.Select(c => c.localPort).ToHashSet();
            if (newPorts.Count > 0 && !newPorts.SetEquals(_localPorts))
            {
                Logger.Log("Sniffer: connection changed — restarting capture");
                OpenCapture(conns);
            }
        }
        catch { }
    }

    public void Stop()
    {
        _reconnectTimer?.Dispose();
        _reconnectTimer = null;
        var dev = _device;
        _device = null;
        if (dev == null) return;
        try { dev.StopCapture(); } catch { }
        try { dev.Close();       } catch { }
        lock (_lock) _streamBufs.Clear();
        Logger.Log("Sniffer: stopped");
    }

    public void Dispose() => Stop();

    // ── Packet arrival ────────────────────────────────────────────────────────

    private void OnPacket(object sender, PacketCapture e)
    {
        try
        {
            var raw = Packet.ParsePacket(e.GetPacket().LinkLayerType, e.GetPacket().Data);
            var tcp = raw.Extract<TcpPacket>();
            if (tcp?.PayloadData is not { Length: > 0 } payload) return;

            var ip = raw.Extract<IPPacket>();
            if (ip == null) return;

            // Only server→client: destination port is the game's local port.
            if (!_localPorts.Contains(tcp.DestinationPort)) return;

            if (payload.Length >= 2)
            {
                ushort segId = (ushort)(payload[0] | (payload[1] << 8));
                Logger.Log($"Sniffer: seg 0x{segId:X4} len={payload.Length}");
            }

            string key = $"{ip.SourceAddress}:{tcp.SourcePort}";

            lock (_lock)
            {
                if (!_streamBufs.TryGetValue(key, out var buf)) buf = [];
                _streamBufs[key] = Drain(Combine(buf, payload));
            }
        }
        catch { }
    }

    // ── Stream parser ─────────────────────────────────────────────────────────

    private byte[] Drain(byte[] buf)
    {
        int i = 0;
        while (i + 2 <= buf.Length)
        {
            ushort pktId    = (ushort)(buf[i] | (buf[i + 1] << 8));
            bool   advanced = false;

            // ── 8-byte ZC_PAR_CHANGE / ZC_LONGPAR_CHANGE ─────────────────────
            if (!advanced && i + 8 <= buf.Length)
            {
                ushort varId = (ushort)(buf[i + 2] | (buf[i + 3] << 8));
                int    val   = ReadLE32(buf, i + 4);

                bool isParChange = pktId is 0x00B0
                                || pktId == PacketIdLongParChange
                                || (DiscoveredPacketId != 0 && pktId == DiscoveredPacketId);

                // Discovery: scan for any 8-byte window that looks like a stat update.
                if (!isParChange && DiscoveredPacketId == 0
                    && IsDiscoverableVarId(varId) && IsPlausibleStatValue(varId, val))
                {
                    DiscoveredPacketId = pktId;
                    Logger.Log($"Sniffer: DISCOVER pkt=0x{pktId:X4} varId={varId} val={val}");
                    Logger.Log($"Sniffer: auto-detected par_change ID = 0x{pktId:X4}");
                    isParChange = true;
                }

                if (isParChange && IsKnownVarId(varId))
                {
                    HandleParChange(pktId, varId, val);
                    i += 8; advanced = true;
                }
            }

            // ── 44-byte ZC_STATUS (full stat snapshot) ────────────────────────
            if (!advanced && i + 44 <= buf.Length)
            {
                bool isStatus = pktId == 0x00BD
                             || (DiscoveredStatusId != 0 && pktId == DiscoveredStatusId);

                if (!isStatus && DiscoveredStatusId == 0 && IsLikelyStatusPacket(buf, i))
                {
                    DiscoveredStatusId = pktId;
                    Logger.Log($"Sniffer: DISCOVER status pkt=0x{pktId:X4}");
                    isStatus = true;
                }

                if (isStatus)
                {
                    HandleStatus(buf, i);
                    i += 44; advanced = true;
                }
            }

            // ── 9-byte ZC_MSG_STATE_CHANGE (buff start/end, no timer) ─────────
            if (!advanced && i + 9 <= buf.Length
                && (pktId == PacketIdStateChange9) && IsValidStateChange(buf, i))
            {
                HandleStateChange(buf, i, remainMs: -1);
                i += 9; advanced = true;
            }

            // ── 25-byte ZC_MSG_STATE_CHANGE2 (buff start with remain time) ────
            if (!advanced && i + 25 <= buf.Length
                && (pktId == PacketIdStateChange25) && IsValidStateChange(buf, i))
            {
                HandleStateChange(buf, i, remainMs: ReadLE32(buf, i + 9));
                i += 25; advanced = true;
            }

            // ── 29-byte ZC_MSG_STATE_CHANGE3 (buff with total + remain time) ──
            if (!advanced && i + 29 <= buf.Length
                && (pktId == PacketIdStateChange29) && IsValidStateChange(buf, i))
            {
                HandleStateChange(buf, i, remainMs: ReadLE32(buf, i + 13));
                i += 29; advanced = true;
            }

            if (!advanced) i++;
        }
        return i == 0 ? buf : buf[i..];
    }

    // ── Packet handlers ───────────────────────────────────────────────────────

    private void HandleParChange(ushort pktId, ushort varId, int val)
    {
        switch (varId)
        {
            case SP_HP:
                Hp = val;
                Logger.Log($"Sniffer: HP={val} (pkt=0x{pktId:X4})");
                if (Hp.HasValue && MaxHp.HasValue) HpUpdated?.Invoke(Hp.Value, MaxHp.Value);
                break;
            case SP_MAXHP:
                MaxHp = val;
                Logger.Log($"Sniffer: MaxHP={val} (pkt=0x{pktId:X4})");
                if (Hp.HasValue && MaxHp.HasValue) HpUpdated?.Invoke(Hp.Value, MaxHp.Value);
                break;
            case SP_SP:
                Sp = val;
                Logger.Log($"Sniffer: SP={val}");
                break;
            case SP_MAXSP:
                MaxSp = val;
                Logger.Log($"Sniffer: MaxSP={val}");
                break;
            case SP_BASE_LEVEL:
                BaseLevel = val;
                Logger.Log($"Sniffer: BaseLevel={val}");
                break;
            case SP_SKILL_POINT:
                SkillPoints = val;
                break;
            case SP_STR: Str = val; break;
            case SP_AGI: Agi = val; break;
            case SP_VIT: Vit = val; break;
            case SP_INT: Int = val; break;
            case SP_DEX: Dex = val; break;
            case SP_LUK: Luk = val; break;
        }
    }

    // ZC_STATUS layout (44 bytes):
    // [0-1] pktId  [2-3] statusPts  [4] str [5] str+ [6] agi [7] agi+
    // [8] vit [9] vit+  [10] int [11] int+  [12] dex [13] dex+  [14] luk [15] luk+
    // [16-43] combat stats (atk, matk, def, mdef, hit, flee, crit, aspd)
    private void HandleStatus(byte[] buf, int i)
    {
        Str = buf[i +  4];
        Agi = buf[i +  6];
        Vit = buf[i +  8];
        Int = buf[i + 10];
        Dex = buf[i + 12];
        Luk = buf[i + 14];
        Logger.Log($"Sniffer: ZC_STATUS STR={Str} AGI={Agi} VIT={Vit} INT={Int} DEX={Dex} LUK={Luk}");
    }

    // ZC_MSG_STATE_CHANGE layout:
    // [0-1] pktId  [2-3] efst_type  [4-7] entityId  [8] flag (1=active, 0=removed)
    // [9..] optional timing fields
    private void HandleStateChange(byte[] buf, int i, int remainMs)
    {
        ushort efst   = (ushort)(buf[i + 2] | (buf[i + 3] << 8));
        bool   active = buf[i + 8] == 1;

        if (active) _activeBuffs[efst] = remainMs;
        else        _activeBuffs.Remove(efst);

        Logger.Log($"Sniffer: Buff {(active ? "+" : "-")}{EfstNames.GetName(efst)} (efst={efst}, remain={remainMs}ms)");
        BuffChanged?.Invoke(efst, active);
    }

    // ── Fingerprinting helpers ─────────────────────────────────────────────────

    // varIDs used only for discovery (HP/SP fire frequently → reliable signal).
    private static bool IsDiscoverableVarId(ushort varId) =>
        varId is SP_HP or SP_MAXHP or SP_SP or SP_MAXSP;

    // All varIDs we handle.
    private static bool IsKnownVarId(ushort varId) =>
        varId is SP_HP or SP_MAXHP or SP_SP or SP_MAXSP
               or SP_BASE_LEVEL or SP_SKILL_POINT
               or SP_STR or SP_AGI or SP_VIT or SP_INT or SP_DEX or SP_LUK;

    private static bool IsPlausibleStatValue(ushort varId, int val) => varId switch
    {
        SP_HP or SP_MAXHP or SP_SP or SP_MAXSP => val is > 0 and < 10_000_000,
        SP_BASE_LEVEL  => val is > 0 and < 200,
        SP_SKILL_POINT => val is >= 0 and < 2000,
        _              => val is > 0 and < 1000,
    };

    // ZC_STATUS fingerprint: stat base values at even offsets 4-14 should all be [1..220].
    private static bool IsLikelyStatusPacket(byte[] buf, int i)
    {
        ushort statusPts = (ushort)(buf[i + 2] | (buf[i + 3] << 8));
        if (statusPts > 2000) return false;
        for (int off = 4; off <= 14; off += 2)
            if (buf[i + off] is 0 or > 220) return false;
        return true;
    }

    // ZC_MSG_STATE_CHANGE sanity check: efst < 2000 and flag ∈ {0,1}.
    private static bool IsValidStateChange(byte[] buf, int i)
    {
        ushort efst = (ushort)(buf[i + 2] | (buf[i + 3] << 8));
        byte   flag = buf[i + 8];
        return efst < 2000 && flag <= 1;
    }

    // ── Byte helpers ──────────────────────────────────────────────────────────

    private static int ReadLE32(byte[] buf, int offset) =>
        buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24);

    private static byte[] Combine(byte[] a, byte[] b)
    {
        if (a.Length == 0) return b;
        var r    = new byte[Math.Min(a.Length + b.Length, 4096)];
        int keep = Math.Max(0, r.Length - b.Length);
        a.AsSpan(Math.Max(0, a.Length - keep), Math.Min(keep, a.Length)).CopyTo(r);
        b.CopyTo(r, r.Length - b.Length);
        return r;
    }

    // ── Network connection discovery ──────────────────────────────────────────

    private record GameConn(string localIp, int localPort, string remoteIp, int remotePort);

    private static List<GameConn> FindGameConnections(string processName, int specificPid = 0)
    {
        System.Diagnostics.Process? proc;
        if (specificPid != 0)
        {
            try { proc = System.Diagnostics.Process.GetProcessById(specificPid); }
            catch { return []; }
        }
        else
        {
            proc = System.Diagnostics.Process.GetProcessesByName(processName).FirstOrDefault();
        }
        if (proc == null) return [];

        uint size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, false, 2, 4, 0);
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetExtendedTcpTable(buf, ref size, false, 2, 4, 0) != 0) return [];

            int count  = Marshal.ReadInt32(buf);
            int stride = Marshal.SizeOf<TcpRow>();
            var result = new List<GameConn>();

            for (int i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<TcpRow>(buf + 4 + i * stride);
                if (row.OwningPid != (uint)proc.Id) continue;
                if (row.State != 5) continue; // MIB_TCP_STATE_ESTAB only
                int remPort = NetPort(row.RemotePort);
                if (remPort is 80 or 443) continue; // skip launcher/HTTPS

                string localIp   = new IPAddress(row.LocalAddr).ToString();
                string remoteIp  = new IPAddress(row.RemoteAddr).ToString();
                int    localPort = NetPort(row.LocalPort);
                result.Add(new GameConn(localIp, localPort, remoteIp, remPort));
            }
            return result;
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    private static int NetPort(uint raw) =>
        (int)(ushort)IPAddress.NetworkToHostOrder((short)(raw & 0xFFFF));

    private static LibPcapLiveDevice? FindDevice(string localIp)
    {
        var target = IPAddress.Parse(localIp);

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            bool hasIp = ni.GetIPProperties().UnicastAddresses
                           .Any(a => a.Address.Equals(target));
            if (!hasIp) continue;

            string guid = ni.Id;
            var matched = CaptureDeviceList.Instance
                .OfType<LibPcapLiveDevice>()
                .FirstOrDefault(d => d.Name.Contains(guid, StringComparison.OrdinalIgnoreCase));
            if (matched != null) return matched;
        }

        return CaptureDeviceList.Instance
            .OfType<LibPcapLiveDevice>()
            .FirstOrDefault(d => !d.Name.Contains("Loopback", StringComparison.OrdinalIgnoreCase));
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable, ref uint pdwSize, bool bOrder,
        uint ulAf, uint TableClass, uint Reserved);

    [StructLayout(LayoutKind.Sequential)]
    private struct TcpRow
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }
}
