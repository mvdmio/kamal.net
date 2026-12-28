using Kamal.Execution;
using Renci.SshNet;

namespace Kamal.Tests.Execution;

[Collection("kamal-config")]
public sealed class SshConnectionPoolTests : IDisposable
{
   private const string HOST = "1.1.1.1";

   private int _opened;

   private static DateTime PastIdleTimeout => DateTime.UtcNow + SshConnectionPool.IdleTimeout + TimeSpan.FromMinutes(1);

   // Intent: a command that runs longer than sshkit.pool_idle_timeout keeps its connection. Losing
   // it leaves Kamal waiting forever, during a deploy with the deploy lock held.
   [Fact]
   public async Task ConnectionStaysOpenWhileACommandRunsPastTheIdleTimeout()
   {
      using var lease = await AcquireAsync();

      SshConnectionPool.EvictIdle(PastIdleTimeout);

      Assert.True(lease.Connection.Client.IsConnected);
   }

   // Intent: commands on one host share its connection, so the first to finish must not expose the others.
   [Fact]
   public async Task ConnectionStaysOpenUntilTheLastCommandOnTheHostEnds()
   {
      using var longCommand = await AcquireAsync();
      var shortCommand = await AcquireAsync();
      Assert.Same(longCommand.Connection, shortCommand.Connection);

      shortCommand.Dispose();
      SshConnectionPool.EvictIdle(PastIdleTimeout);

      Assert.True(longCommand.Connection.Client.IsConnected);
   }

   // Intent: the idle timeout still closes unused connections, counted from the end of the last command.
   [Fact]
   public async Task UnusedConnectionClosesOnceTheIdleTimeoutPasses()
   {
      var lease = await AcquireAsync();
      var connection = lease.Connection;
      lease.Dispose();

      SshConnectionPool.EvictIdle(DateTime.UtcNow);
      Assert.True(connection.Client.IsConnected);

      SshConnectionPool.EvictIdle(PastIdleTimeout);
      Assert.False(connection.Client.IsConnected);

      using var next = await AcquireAsync();
      Assert.True(next.Connection.Client.IsConnected);
      Assert.Equal(2, _opened);
   }

   public void Dispose() => SshConnectionPool.DisconnectAll();

   private Task<SshConnectionLease> AcquireAsync() =>
      SshConnectionPool.AcquireAsync(
         HOST,
         (_, _) =>
         {
            _opened++;
            return Task.FromResult(new PooledSshConnection(new ConnectedClient()));
         },
         CancellationToken.None);

   private sealed class ConnectedClient() : SshClient(HOST, "user", "password")
   {
      private bool _disposed;

      public override bool IsConnected => !_disposed;

      protected override void Dispose(bool disposing)
      {
         _disposed = true;
         base.Dispose(disposing);
      }
   }
}
