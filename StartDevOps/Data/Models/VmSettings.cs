namespace StartDevOps.Models;

public class VmSettings
{
    public string WorkingDirectory { get; set; } = "/tmp/vm-workspace";
    public int AutoShutdownMinutes { get; set; } = 30;
}