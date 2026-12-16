namespace StartDevOps;

public class VmSettings
{
    public int AutoShutdownMinutes { get; set; } = 30;
    public string ShellPath { get; set; } = "/bin/bash";
    public string WorkingDirectory { get; set; } = "/tmp/vm-workspace";
}
