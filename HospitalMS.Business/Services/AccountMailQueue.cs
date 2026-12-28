using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HospitalMS.Business.Services;

public enum AccountMailKind { PasswordReset, EmailVerification }

public sealed record AccountMail(AccountMailKind Kind, string? Account = null, Guid UserId = default);

/// <summary>
/// Emails about accounts that a request asks for. The account is looked up after the request was answered, so neither the answer nor
/// the time it takes tells whether there is one. That takes a moment and happens in memory: what was typed may be anything, even a
/// password, and must not be stored. From then on the outbox looks after the message.
/// </summary>
public sealed class AccountMailQueue
{
    private const int Capacity = 200;

    private readonly Channel<AccountMail> _channel = Channel.CreateBounded<AccountMail>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public void Add(AccountMail mail) => _channel.Writer.TryWrite(mail);

    public IAsyncEnumerable<AccountMail> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);
}

public sealed class AccountMailWorker(AccountMailQueue queue, IServiceScopeFactory scopes, MessageSignal signal, ILogger<AccountMailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var mail in queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IAccountRecoveryService>().QueueAsync(mail, stoppingToken);
                    signal.Set();
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("An account email ({Kind}) could not be prepared: {Error}.", mail.Kind, ex.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The application stops.
        }
    }
}
