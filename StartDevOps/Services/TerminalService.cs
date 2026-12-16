using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using StartDevOps.Data;
using StartDevOps.Models;

namespace StartDevOps.Services;

public class TerminalService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly VmService _vmService;
    private readonly List<string> _outputBuffer = new();
    private readonly object _bufferLock = new();

    public TerminalService(IDbContextFactory<AppDbContext> dbFactory, VmService vmService)
    {
        _dbFactory = dbFactory;
        _vmService = vmService;

        _vmService.OnOutputReceived += (output) =>
        {
            lock (_bufferLock)
            {
                _outputBuffer.Add(output);
                if (_outputBuffer.Count > 5000)
                    _outputBuffer.RemoveRange(0, 1000);
            }
            OnNewOutput?.Invoke(output);
        };
    }

    public event Action<string>? OnNewOutput;

    public string GetOutputBuffer()
    {
        lock (_bufferLock)
        {
            return string.Join("\n", _outputBuffer);
        }
    }

    public async Task<string> ExecuteCommandAsync(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return "";

        // Execute command in VM
        var error = _vmService.SendCommand(command);
        if (!string.IsNullOrEmpty(error))
            return error;

        // Save command to database
        using var db = _dbFactory.CreateDbContext();
        var terminalCommand = new TerminalCommand
        {
            SessionId = _vmService.CurrentSession?.Id ?? 0,
            Command = command,
            Output = "",
            ExitCode = 0,
            ExecutedAt = DateTime.UtcNow
        };
        db.TerminalCommands.Add(terminalCommand);
        await db.SaveChangesAsync();

        return "";
    }

    public void ClearBuffer()
    {
        lock (_bufferLock)
        {
            _outputBuffer.Clear();
        }
    }
}
