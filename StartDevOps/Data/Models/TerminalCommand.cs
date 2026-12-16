namespace StartDevOps.Models;

public class TerminalCommand
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public string Command { get; set; } = "";
    public string Output { get; set; } = "";
    public int ExitCode { get; set; }
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;
}
