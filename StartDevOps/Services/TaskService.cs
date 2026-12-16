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

    /// <summary>
    /// Список для страницы «Задачи»: только самостоятельные задачи
    /// (не входящие в лабораторные) и сами лабораторные как единые элементы.
    /// </summary>
    public async Task<List<PracticeTask>> GetStandaloneTasksAsync()
    {
        using var db = _dbFactory.CreateDbContext();
        return await db.Tasks.Where(t => t.LabId == null).OrderBy(t => t.Id).ToListAsync();
    }

    /// <summary>Задачи, входящие в лабораторную, в порядке выполнения.</summary>
    public async Task<List<PracticeTask>> GetLabTasksAsync(int labId)
    {
        using var db = _dbFactory.CreateDbContext();
        return await db.Tasks
            .Where(t => t.LabId == labId)
            .OrderBy(t => t.LabOrder).ThenBy(t => t.Id)
            .ToListAsync();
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

        // Убираем ссылку на удаляемую задачу из всех лабораторных
        var labs = await db.Laboratories.ToListAsync();
        foreach (var lab in labs)
        {
            var ids = lab.GetTaskIds();
            if (ids.Remove(id))
            {
                lab.TaskIds = ids;
                db.Entry(lab).State = EntityState.Modified;
            }
        }

        await db.SaveChangesAsync();
        return true;
    }

    // ---------- Лабораторные (CRUD) ----------

    public async Task<List<Laboratory>> GetLabsAsync()
    {
        using var db = _dbFactory.CreateDbContext();
        return await db.Laboratories.OrderBy(l => l.Id).ToListAsync();
    }

    public async Task<Laboratory?> GetLabByIdAsync(int id)
    {
        using var db = _dbFactory.CreateDbContext();
        return await db.Laboratories.FindAsync(id);
    }

    public async Task<Laboratory> CreateLabAsync(Laboratory lab)
    {
        using var db = _dbFactory.CreateDbContext();
        lab.CreatedAt = DateTime.UtcNow;
        db.Laboratories.Add(lab);
        await db.SaveChangesAsync();
        await SyncLabTasksAsync(db, lab);
        await db.SaveChangesAsync();
        return lab;
    }

    public async Task<bool> UpdateLabAsync(Laboratory lab)
    {
        using var db = _dbFactory.CreateDbContext();
        var existing = await db.Laboratories.FindAsync(lab.Id);
        if (existing == null) return false;

        existing.Title = lab.Title;
        existing.Description = lab.Description;
        existing.TaskIdsJson = lab.TaskIdsJson;
        await SyncLabTasksAsync(db, existing);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteLabAsync(int id)
    {
        using var db = _dbFactory.CreateDbContext();
        var existing = await db.Laboratories.FindAsync(id);
        if (existing == null) return false;

        // Задачи лабораторной становятся обычными самостоятельными задачами
        var tasks = await db.Tasks.Where(t => t.LabId == id).ToListAsync();
        foreach (var t in tasks)
        {
            t.LabId = null;
            t.LabOrder = 0;
        }

        db.Laboratories.Remove(existing);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Проставляет у задач ссылки LabId/LabOrder согласно списку лабораторной.</summary>
    private static async Task SyncLabTasksAsync(AppDbContext db, Laboratory lab)
    {
        var ids = lab.GetTaskIds();
        var tasks = await db.Tasks.Where(t => t.LabId == lab.Id || ids.Contains(t.Id)).ToListAsync();

        foreach (var t in tasks)
        {
            var order = ids.IndexOf(t.Id);
            if (order >= 0)
            {
                t.LabId = lab.Id;
                t.LabOrder = order + 1;
            }
            else
            {
                t.LabId = null;
                t.LabOrder = 0;
            }
        }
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

    /// <summary>
    /// Создаёт примеры, если база пуста:
    /// 1. Самостоятельную задачу «Создание папки» (ВМ при запуске — новая).
    /// 2. Лабораторную «Работа с файлами и директориями» из трёх задач
    ///    (ВМ между задачами не очищается: каждая следующая задача
    ///    выполняется поверх результата предыдущей).
    /// </summary>
    public async Task SeedExampleTaskAsync()
    {
        using var db = _dbFactory.CreateDbContext();
        if (await db.Tasks.AnyAsync()) return;

        // ----- Пример самостоятельной задачи -----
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

        // ----- Пример лабораторной: ВМ НЕ очищается между задачами -----
        var lab = new Laboratory
        {
            Title = "Лабораторная: работа с файлами и директориями",
            Description =
                "Практикуем базовые файловые операции Linux. Задачи выполняются последовательно\n" +
                "на одной и той же виртуальной машине: ВМ между задачами НЕ очищается,\n" +
                "поэтому решение каждой следующей задачи базируется на решении предыдущей.\n\n" +
                "Порядок выполнения:\n" +
                "1. Создайте папку\n" +
                "2. Создайте файл и запишите в него результат команды ls -la\n" +
                "3. Переименуйте файл\n\n" +
                "Открывайте задачи по порядку и нажимайте «Проверить» после каждой.",
            CreatedAt = DateTime.UtcNow
        };
        db.Laboratories.Add(lab);
        await db.SaveChangesAsync(); // получаем lab.Id

        var labTasks = new List<PracticeTask>
        {
            new PracticeTask
            {
                Title = "Шаг 1. Создание папки",
                Description =
                    "В домашней директории виртуальной машины создайте папку с именем \"lab\".\n\n" +
                    "Команда для справки: mkdir\n" +
                    "Эта папка понадобится в следующих задачах лабораторной.",
                LabId = lab.Id,
                LabOrder = 1,
                CheckScripts = new List<string>
                {
                    "[ -d \"$HOME/lab\" ] && echo 'Папка lab найдена' || { echo 'Папка lab не найдена'; exit 1; }"
                }
            },
            new PracticeTask
            {
                Title = "Шаг 2. Файл со списком содержимого",
                Description =
                    "Внутри папки \"lab\" создайте файл listing.txt и запишите в него\n" +
                    "результат команды ls -la (подсказка: перенаправление вывода >).\n\n" +
                    "Пример: ls -la > lab/listing.txt\n" +
                    "Папка \"lab\" была создана в предыдущей задаче — ВМ не сбрасывается.",
                LabId = lab.Id,
                LabOrder = 2,
                CheckScripts = new List<string>
                {
                    "[ -f \"$HOME/lab/listing.txt\" ] && echo 'Файл lab/listing.txt найден' || { echo 'Файл lab/listing.txt не найден'; exit 1; }",
                    "grep -qE '^total [0-9]+' \"$HOME/lab/listing.txt\" && echo 'В файле есть вывод ls -la' || { echo 'Похоже, в файле нет результата ls -la'; exit 1; }"
                }
            },
            new PracticeTask
            {
                Title = "Шаг 3. Переименование файла",
                Description =
                    "Переименуйте файл \"lab/listing.txt\" в \"lab/directory-list.txt\"\n" +
                    "(команда mv). Файл был создан в предыдущей задаче лабораторной.\n\n" +
                    "Старый файл \"listing.txt\" остаться не должен.",
                LabId = lab.Id,
                LabOrder = 3,
                CheckScripts = new List<string>
                {
                    "[ -f \"$HOME/lab/directory-list.txt\" ] && echo 'Файл directory-list.txt найден' || { echo 'Файл directory-list.txt не найден'; exit 1; }",
                    "[ ! -e \"$HOME/lab/listing.txt\" ] && echo 'Старый файл отсутствует — переименован корректно' || { echo 'Файл listing.txt всё ещё существует'; exit 1; }"
                }
            }
        };

        db.Tasks.AddRange(labTasks);
        lab.TaskIds = labTasks.Select(t => t.Id).ToList();
        db.Entry(lab).State = EntityState.Modified;
        await db.SaveChangesAsync();
    }
}
