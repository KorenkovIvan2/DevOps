using System.ComponentModel.DataAnnotations;

namespace StartDevOps.Models;

public class UserProfile
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Username { get; set; } = "student";

    [MaxLength(200)]
    public string DisplayName { get; set; } = "Студент";

    public string AvatarUrl { get; set; } = "";
    public int CompletedLessons { get; set; } = 0;
    public int TotalPracticeTime { get; set; } = 0; // minutes
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
