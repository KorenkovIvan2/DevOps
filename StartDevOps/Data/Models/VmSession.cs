using System.ComponentModel.DataAnnotations;

namespace StartDevOps.Models;

public class VmSession
{
    public int Id { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = "Stopped"; // Running, Stopped, Starting, Stopping

    public DateTime StartedAt { get; set; }
    public DateTime? StoppedAt { get; set; }
    public int ProcessId { get; set; }
    public string WorkingDirectory { get; set; } = "/tmp/vm-workspace";
    public int UserId { get; set; }
}
