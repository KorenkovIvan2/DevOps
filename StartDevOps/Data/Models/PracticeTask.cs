using System.Text.Json;

namespace StartDevOps.Models;

/// <summary>
/// Задача для практики (создаётся администратором).
/// Содержит наименование, описание требований и bash-скрипты проверки.
/// </summary>
public class PracticeTask
{
    public int Id { get; set; }

    /// <summary>Наименование задачи</summary>
    public string Title { get; set; } = "";

    /// <summary>Описание требования к студенту</summary>
    public string Description { get; set; } = "";

    /// <summary>Bash-скрипты проверки ответа, сериализованные в JSON (хранение в SQLite)</summary>
    public string CheckScriptsJson { get; set; } = "[]";

    /// <summary>
    /// Идентификатор лабораторной, в которую входит задача (null — обычная самостоятельная задача).
    /// Задачи, входящие в лабораторную, не отображаются в общем списке задач:
    /// список формирует Laboratory.LabTaskIds.
    /// </summary>
    public int? LabId { get; set; }

    /// <summary>Порядковый номер задачи внутри лабораторной (начиная с 1)</summary>
    public int LabOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Список bash-скриптов проверки (каждый скрипт — отдельная проверка)</summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public List<string> CheckScripts
    {
        get => GetCheckScripts();
        set => CheckScriptsJson = JsonSerializer.Serialize(value ?? new List<string>());
    }

    public List<string> GetCheckScripts()
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(CheckScriptsJson) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }
}
