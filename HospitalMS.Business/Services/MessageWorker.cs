using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HospitalMS.Business.Services;

/// <summary>Lets the outbox be looked at now instead of at its next turn, for someone who waits for an email.</summary>
public sealed class MessageSignal
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void Set()
    {
        try { _signal.Release(); }
        catch (SemaphoreFullException) { } // it is set already
    }

    public Task WaitAsync(TimeSpan atMost, CancellationToken cancellationToken) => _signal.WaitAsync(atMost, cancellationToken);
}

/// <summary>Sends messages and adds reminders, outside of any request. More than one API can run it at the same time.</summary>
public sealed class MessageWorker(IServiceScopeFactory scopes, HospitalConfig config, MessageSignal signal, ILogger<MessageWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5), ReminderInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        long nextReminders = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            // Without a request nobody else reads the hospital's name and time zone.
            await config.RefreshIfDueAsync();
            if (Environment.TickCount64 >= nextReminders)
            {
                await RunAsync<IAppointmentReminderService>("adding reminders", s => s.AddDueAsync(stoppingToken), stoppingToken);
                nextReminders = Environment.TickCount64 + (long)ReminderInterval.TotalMilliseconds;
            }
            await RunAsync<IMessageDeliveryService>("sending messages", s => s.DeliverDueAsync(stoppingToken), stoppingToken);

            try { await signal.WaitAsync(Interval, stoppingToken); }
            catch (OperationCanceledException) { }
        }
    }

    private async Task RunAsync<T>(string what, Func<T, Task> run, CancellationToken stoppingToken) where T : notnull
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await run(scope.ServiceProvider.GetRequiredService<T>());
        }
        catch (Exception ex)
        {
            // A database that is away for a moment must not end the worker.
            if (!stoppingToken.IsCancellationRequested) logger.LogWarning("There was a problem with {What}: {Error}. It is tried again.", what, ex.GetType().Name);
        }
    }
}
