using System.Collections.Concurrent;
using Renci.SshNet;

namespace Kamal.Execution;

/// <summary>
/// A pooled SSH connection: the target client plus, when a jump proxy is configured,
/// the bastion client and the local forwarded port tunnelling to the target.
/// </summary>
internal sealed class PooledSshConnection : IDisposable
{
   private readonly Lock _usageLock = new();
   private int _users;
   private bool _retired;
   private DateTime _lastUsedUtc = DateTime.UtcNow;

   public PooledSshConnection(SshClient client, SshClient? jumpClient = null, ForwardedPortLocal? forwardedPort = null)
   {
      Client = client;
      JumpClient = jumpClient;
      ForwardedPort = forwardedPort;
   }

   public SshClient Client { get; }
   public SshClient? JumpClient { get; }
   public ForwardedPortLocal? ForwardedPort { get; }

   /// <summary>Marks the connection as in use. False once <see cref="TryRetire"/> has claimed it for closing.</summary>
   public bool TryAcquire()
   {
      lock (_usageLock)
      {
         if (_retired)
            return false;

         _users++;

         return true;
      }
   }

   public void Release()
   {
      lock (_usageLock)
      {
         _users--;
         _lastUsedUtc = DateTime.UtcNow;
      }
   }

   /// <summary>Claims the connection for closing if nothing uses it and its last use ended before <paramref name="cutoffUtc"/>.</summary>
   public bool TryRetire(DateTime cutoffUtc)
   {
      lock (_usageLock)
      {
         if (_users > 0 || _lastUsedUtc >= cutoffUtc)
            return false;

         _retired = true;

         return true;
      }
   }

   public void Dispose()
   {
      try
      {
         Client.Dispose();
      }
      catch
      {
         // Best-effort teardown.
      }

      try
      {
         if (ForwardedPort is { IsStarted: true })
            ForwardedPort.Stop();
      }
      catch
      {
      }

      try
      {
         JumpClient?.Dispose();
      }
      catch
      {
      }
   }
}

/// <summary>
/// One use of a pooled connection. Hold it for as long as a command or transfer runs: a leased
/// connection never counts as idle, and SSH.NET leaves a command waiting forever when its client
/// is disposed underneath it.
/// </summary>
internal sealed class SshConnectionLease(PooledSshConnection connection) : IDisposable
{
   public PooledSshConnection Connection { get; } = connection;

   public void Dispose() => Connection.Release();
}

/// <summary>
/// Connection reuse keyed by host (SSHKit's <c>Netssh.pool</c>): connections are shared across
/// commands and evicted once unused for the configured idle timeout (<c>sshkit.pool_idle_timeout</c>).
/// </summary>
internal static class SshConnectionPool
{
   private static readonly ConcurrentDictionary<string, Task<PooledSshConnection>> Connections = new();
   private static Timer? _cleanupTimer;
   private static readonly Lock CleanupLock = new();

   /// <summary>How long a pooled connection may go unused before it is closed; set from <c>config.sshkit.pool_idle_timeout</c>.</summary>
   public static TimeSpan IdleTimeout { get; set; } = TimeSpan.FromSeconds(900);

   public static async Task<SshConnectionLease> AcquireAsync(string host, Func<string, CancellationToken, Task<PooledSshConnection>> factory, CancellationToken cancellationToken)
   {
      EnsureCleanupTimer();

      // A pooled connection that went idle and dropped is replaced on the next attempt; the
      // retry cap guards against a host that keeps dropping immediately after connecting, which
      // would otherwise spin tight (rebuild → observe disconnected → rebuild) until cancellation.
      const int maxAttempts = 3;

      for (var attempt = 1; ; attempt++)
      {
         cancellationToken.ThrowIfCancellationRequested();

         var task = Connections.GetOrAdd(host, h => factory(h, cancellationToken));
         PooledSshConnection connection;

         try
         {
            connection = await task.ConfigureAwait(false);
         }
         catch
         {
            Connections.TryRemove(new KeyValuePair<string, Task<PooledSshConnection>>(host, task));
            throw;
         }

         if (connection.Client.IsConnected && connection.TryAcquire())
            return new SshConnectionLease(connection);

         // Dropped, or retired as idle since the lookup: remove it and retry with a fresh one.
         if (Connections.TryRemove(new KeyValuePair<string, Task<PooledSshConnection>>(host, task)))
            connection.Dispose();

         if (attempt >= maxAttempts)
            throw new ExecuteError(host, $"Could not establish a connected SSH session to {host} after {maxAttempts} attempts.");
      }
   }

   /// <summary>Closes all pooled connections (used on shutdown and between test runs).</summary>
   public static void DisconnectAll()
   {
      foreach (var (host, task) in Connections.ToArray())
      {
         if (!Connections.TryRemove(new KeyValuePair<string, Task<PooledSshConnection>>(host, task)))
            continue;

         if (task.IsCompletedSuccessfully)
            task.Result.Dispose();
      }
   }

   private static void EnsureCleanupTimer()
   {
      if (_cleanupTimer is not null)
         return;

      lock (CleanupLock)
      {
         _cleanupTimer ??= new Timer(_ => EvictIdle(DateTime.UtcNow), null, TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(60));
      }
   }

   internal static void EvictIdle(DateTime nowUtc)
   {
      var cutoff = nowUtc - IdleTimeout;

      foreach (var (host, task) in Connections.ToArray())
      {
         if (!task.IsCompletedSuccessfully)
            continue;

         var connection = task.Result;

         if (connection.TryRetire(cutoff) && Connections.TryRemove(new KeyValuePair<string, Task<PooledSshConnection>>(host, task)))
            connection.Dispose();
      }
   }
}
