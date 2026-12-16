using System.Diagnostics;
using System.Threading;
using Microsoft.EntityFrameworkCore;
using StartDevOps.Data;
using StartDevOps.Models;

namespace StartDevOps.Services;

public class VmService : IDisposable
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IConfiguration _configuration;
    private Process? _shellProcess;
    private VmSession? _currentSession;
    private Timer? _autoShutdownTimer;
    private readonly object _lock = new();

    public VmService(IDbContextFactory<AppDbContext> dbFactory, IConfiguration configuration)
    {
        _dbFactory = dbFactory;
        _configuration = configuration;
    }

    public bool IsRunning => _shellProcess != null && !_shellProcess.HasExited;
    public VmSession? CurrentSession => _currentSession;

    public event Action? OnStatusChanged;
    public event Action<string>? OnOutputReceived;

    /// <summary>
    /// Запуск «новой» ВМ: рабочая директория полностью пересоздаётся,
    /// поэтому каждая самостоятельная задача стартует с чистого окружения.
    /// </summary>
    public async Task<VmSession> StartAsync()
        => await StartInternalAsync(resetWorkspace: true);

    /// <summary>
    /// Запуск ВМ без очистки рабочей директории (используется лабораторными,
    /// где решение следующей задачи базируется на решении предыдущей).
    /// </summary>
    public async Task<VmSession> StartKeepStateAsync()
        => await StartInternalAsync(resetWorkspace: false);

    private async Task<VmSession> StartInternalAsync(bool resetWorkspace)
    {
        var workDir = _configuration["VmSettings:WorkingDirectory"] ?? "/tmp/vm-workspace";
        
        lock (_lock)
        {
            if (IsRunning)
                throw new InvalidOperationException("ВМ уже запущена");

            
            if (!Directory.Exists(workDir))
                Directory.CreateDirectory(workDir);

            // Новая задача должна стартовать на «новой» машине: полностью
            // пересоздаём рабочую директорию. Для лабораторных
            // (resetWorkspace=false) состояние сохраняется.
            if (resetWorkspace)
            {
                try { Directory.Delete(workDir, recursive: true); } catch { }
                Directory.CreateDirectory(workDir);
            }

            _shellProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    WorkingDirectory = workDir,
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    Environment =
                    {
                        ["HOME"] = workDir,
                        ["USER"] = "student",
                        ["PS1"] = "[student@startdevops ~]$ ",
                        ["TERM"] = "xterm-256color",
                        ["PATH"] = "/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin"
                    }
                },
                EnableRaisingEvents = true
            };

            _shellProcess.OutputDataReceived += (s, e) =>
            {
                if (e.Data != null)
                    OnOutputReceived?.Invoke(e.Data);
            };

            _shellProcess.ErrorDataReceived += (s, e) =>
            {
                if (e.Data != null)
                    OnOutputReceived?.Invoke(e.Data);
            };

            _shellProcess.Exited += (s, e) =>
            {
                _ = StopInternalAsync();
            };

            _shellProcess.Start();
            _shellProcess.BeginOutputReadLine();
            _shellProcess.BeginErrorReadLine();

            // Send welcome message
            SendCommand("echo '╔══════════════════════════════════════════════╗'");
            SendCommand("echo '║   Welcome to StartDevOps Virtual Machine    ║'");
            SendCommand("echo '║   Linux Fedora - Practice Environment       ║'");
            SendCommand("echo '╚══════════════════════════════════════════════╝'");
            SendCommand("echo ''");
            SendCommand("echo 'Auto-shutdown in 30 minutes. Good luck!'");
            SendCommand("echo ''");
        }

        // Save session to DB
        using var db = _dbFactory.CreateDbContext();
        _currentSession = new VmSession
        {
            Status = "Running",
            StartedAt = DateTime.UtcNow,
            ProcessId = _shellProcess.Id,
            WorkingDirectory = workDir,
            UserId = 1
        };
        db.VmSessions.Add(_currentSession);
        await db.SaveChangesAsync();

        // Setup auto-shutdown timer (30 minutes)
        var autoShutdownMinutes = int.Parse(_configuration["VmSettings:AutoShutdownMinutes"] ?? "30");
        _autoShutdownTimer = new Timer(async _ => await StopAsync(), null,
            TimeSpan.FromMinutes(autoShutdownMinutes), Timeout.InfiniteTimeSpan);

        OnStatusChanged?.Invoke();
        return _currentSession;
    }

    public async Task RestartAsync()
    {
        await StopAsync();
        await Task.Delay(500);
        await StartAsync();
    }

    public async Task StopAsync()
    {
        await StopInternalAsync();
        OnStatusChanged?.Invoke();
    }

    private async Task StopInternalAsync()
    {
        lock (_lock)
        {
            _autoShutdownTimer?.Dispose();
            _autoShutdownTimer = null;

            if (_shellProcess != null && !_shellProcess.HasExited)
            {
                try
                {
                    _shellProcess.Kill(entireProcessTree: true);
                    _shellProcess.WaitForExit(3000);
                }
                catch { }
            }

            _shellProcess?.Dispose();
            _shellProcess = null;
        }

        if (_currentSession != null)
        {
            using var db = _dbFactory.CreateDbContext();
            var session = await db.VmSessions.FindAsync(_currentSession.Id);
            if (session != null)
            {
                session.Status = "Stopped";
                session.StoppedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }
            _currentSession = null;
        }
    }

    public string SendCommand(string command)
    {
        if (!IsRunning || _shellProcess == null)
            return "ВМ не запущена";

        try
        {
            _shellProcess.StandardInput.WriteLine(command);
            _shellProcess.StandardInput.Flush();
            return "";
        }
        catch (Exception ex)
        {
            return $"Ошибка: {ex.Message}";
        }
    }

    public void Dispose()
    {
        _autoShutdownTimer?.Dispose();
        if (_shellProcess != null && !_shellProcess.HasExited)
        {
            try { _shellProcess.Kill(entireProcessTree: true); } catch { }
            _shellProcess.Dispose();
        }
    }
}
