using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StartDevOps.Data;
using StartDevOps.Models;

namespace StartDevOps.Services;

/// <summary>Результат одной проверки (bash-скрипта)</summary>
public class CheckResult
{
    public string Script { get; set; } = "";
    public string Output { get; set; } = "";
    public bool Passed { get; set; }
}

/// <summary>
/// Сервис задач: CRUD для администратора + запуск bash-скриптов проверки
/// в рабочей директории виртуальной машины.
/// </summary>
public class TaskService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IConfiguration _configuration;

    public TaskService(IDbContextFactory<AppDbContext> dbFactory, IConfiguration configuration)
    {
        _dbFactory = dbFactory;
        _configuration = configuration;
    }

    private string WorkDir => _configuration["VmSettings:WorkingDirectory"] ?? "/tmp/vm-workspace";

    // ---------- CRUD ----------

    public async Task<List<PracticeTask>> GetAllAsync()
    {
        using var db = _dbFactory.CreateDbContext();
        return await db.Tasks.OrderBy(t => t.Id).ToListAsync();
    }

    public async Task<PracticeTask?> GetByIdAsync(int id)
    {
        using var db = _dbFactory.CreateDbContext();
        return await db.Tasks.FindAsync(id);
    }

    public async Task<PracticeTask> CreateAsync(PracticeTask task)
    {
        using var db = _dbFactory.CreateDbContext();
        task.CreatedAt = DateTime.UtcNow;
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        return task;
    }

    public async Task<bool> UpdateAsync(PracticeTask task)
    {
        using var db = _dbFactory.CreateDbContext();
        var existing = await db.Tasks.FindAsync(task.Id);
        if (existing == null) return false;

        existing.Title = task.Title;
        existing.Description = task.Description;
        existing.CheckScriptsJson = task.CheckScriptsJson;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _dbFactory.CreateDbContext();
        var existing = await db.Tasks.FindAsync(id);
        if (existing == null) return false;

        db.Tasks.Remove(existing);
        await db.SaveChangesAsync();
        return true;
    }

    // ---------- Проверка ----------

    /// <summary>
    /// Выполняет все bash-скрипты проверки задачи в рабочей директории ВМ
    /// и возвращает результат каждого скрипта.
    /// </summary>
    public async Task<List<CheckResult>> RunChecksAsync(PracticeTask task)
    {
        var results = new List<CheckResult>();

        if (!Directory.Exists(WorkDir))
            Directory.CreateDirectory(WorkDir);

        foreach (var script in task.GetCheckScripts())
        {
            if (string.IsNullOrWhiteSpace(script)) continue;

            var result = new CheckResult { Script = script.Trim() };
            try
            {
                using var process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "/bin/bash",
                        ArgumentList = { "-c", script },
                        WorkingDirectory = WorkDir,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        Environment =
                        {
                            // HOME совпадает с домашней директорией ВМ (VmService),
                            // поэтому проверки видят результат работы студента
                            ["HOME"] = WorkDir,
                            ["USER"] = "student"
                        }
                    },
                    EnableRaisingEvents = true
                };

                var stdout = new System.Text.StringBuilder();
                var stderr = new System.Text.StringBuilder();
                process.OutputDataReceived += (s, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
                process.ErrorDataReceived += (s, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                try
                {
                    await process.WaitForExitAsync(cts.Token);
                }
                catch (OperationCanceledException)
                {
                    try { process.Kill(true); } catch { }
                    result.Passed = false;
                    result.Output = "Таймаут выполнения скрипта (30 сек)";
                    results.Add(result);
                    continue;
                }

                result.Passed = process.ExitCode == 0;
                var output = stdout.ToString().Trim();
                var error = stderr.ToString().Trim();
                result.Output = string.Join("\n", new[] { output, error }
                    .Where(x => !string.IsNullOrEmpty(x)));
                if (string.IsNullOrEmpty(result.Output))
                    result.Output = result.Passed ? "OK" : $"Код возврата: {process.ExitCode}";
            }
            catch (Exception ex)
            {
                result.Passed = false;
                result.Output = $"Ошибка запуска скрипта: {ex.Message}";
            }

            results.Add(result);
        }

        return results;
    }

    // ---------- Демо-данные ----------

    /// <summary>Создаёт пример задачи «Создание папки», если база пуста.</summary>
    public async Task SeedExampleTaskAsync()
    {
        using var db = _dbFactory.CreateDbContext();
        if (await db.Tasks.AnyAsync()) return;

        var example = new PracticeTask
        {
            Title = "Создание папки",
            Description =
                "Создайте в домашней директории виртуальной машину папку с именем \"projects\".\n\n" +
                "Требования:\n" +
                "1. Папка должна называться ровно \"projects\"\n" +
                "2. Объект должен быть именно директорией (а не файлом)\n" +
                "3. Внутри папки должен находиться файл README.md\n\n" +
                "Подсказка: используйте команды mkdir и echo.",
            CheckScripts = new List<string>
            {
                // Проверка 1: папка projects существует
                "[ -d \"$HOME/projects\" ] && echo 'Папка projects найдена' || { echo 'Папка projects не найдена'; exit 1; }",
                // Проверка 2: это именно директория
                "test -d \"$HOME/projects\" && echo 'Объект является директорией'",
                // Проверка 3: внутри есть README.md
                "[ -f \"$HOME/projects/README.md\" ] && echo 'Файл README.md присутствует' || { echo 'Внутри папки нет файла README.md'; exit 1; }"
            }
        };

        db.Tasks.Add(example);
        await db.SaveChangesAsync();
    }
}
