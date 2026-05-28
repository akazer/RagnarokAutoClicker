namespace RagnarokAutoClicker;

static class Program
{
    [STAThread]
    static void Main()
    {
        NativeMethods.timeBeginPeriod(1); // 1 ms timer resolution — makes Task.Delay(1) actually ~1ms
        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
        finally
        {
            NativeMethods.timeEndPeriod(1);
        }
    }
}
