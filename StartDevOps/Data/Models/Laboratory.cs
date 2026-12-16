using System.Text.Json;

namespace StartDevOps.Models;

/// <summary>
/// Лабораторная — группа задач, для которых виртуальная машина НЕ очищается:
/// решение каждой следующей задачи базируется на решении предыдущей.
/// В списке задач лабораторная отображается как один элемент;
/// входящие в неё задачи (PracticeTask с заполненным LabId) из общего списка скрыты.
/// </summary>
public class Laboratory
{
    public int Id { get; set; }

    /// <summary>Наименование лабораторной</summary>
    public string Title { get; set; } = "";

    /// <summary>Общее описание лабораторной (что изучаем / общий контекст)</summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// JSON-массив идентификаторов задач, входящих в лабораторную, в порядке выполнения.
    /// </summary>
    public string TaskIdsJson { get; set; } = "[]";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Список id задач в порядке выполнения (не маппится на колонку БД)</summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public List<int> TaskIds
    {
        get => GetTaskIds();
        set => TaskIdsJson = JsonSerializer.Serialize(value ?? new List<int>());
    }

    public List<int> GetTaskIds()
    {
        try
        {
            return JsonSerializer.Deserialize<List<int>>(TaskIdsJson) ?? new List<int>();
        }
        catch
        {
            return new List<int>();
        }
    }
}
