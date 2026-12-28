using System.Text;
using Kamal.Execution;
using Kamal.Tests.Cli;

namespace Kamal.Tests.Execution;

public sealed class SshBackendTests
{
   // Changelog 2.12.0: --raw writes unmodified stdout, for piping.
   [Fact]
   public async Task RawStdoutIsCopiedByteForByte()
   {
      var bytes = Encoding.Latin1.GetBytes(CliTestHarness.GzipFile);
      using var channel = new MemoryStream(bytes);
      using var rawStdout = new MemoryStream();

      await SshBackend.ReadStdoutAsync(channel, new StringBuilder(), (_, _) => { }, rawStdout, CancellationToken.None);

      Assert.Equal(bytes, rawStdout.ToArray());
   }
}
