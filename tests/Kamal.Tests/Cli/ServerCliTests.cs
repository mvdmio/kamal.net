using Kamal.Cli;

namespace Kamal.Tests.Cli;

/// <summary>Port of the high-value parts of <c>test/cli/server_test.rb</c>.</summary>
[Collection("kamal-config")]
public sealed class ServerCliTests
{
   [Fact]
   public async Task ExecWritesOutputPerHost()
   {
      using var harness = new CliTestHarness();
      harness.RespondTo("date", "Today\n");

      var exitCode = await harness.Run("server", "exec", "date");

      Assert.Equal(0, exitCode);
      Assert.Contains("Running 'date' on 1.1.1.1, 1.1.1.2...", harness.Output);
      Assert.Contains("App Host: 1.1.1.1", harness.Output);
      Assert.Contains("App Host: 1.1.1.2", harness.Output);
      Assert.Contains("Today", harness.Output);
   }

   // Changelog 2.12.0: --raw writes unmodified stdout, for piping.
   [Fact]
   public async Task ExecRawWritesOnlyTheCommandsBytesToStdout()
   {
      using var harness = new CliTestHarness();
      harness.RespondTo("date", "Today\n");

      var exitCode = await harness.Run("server", "exec", "date", "--raw");

      Assert.Equal(0, exitCode);
      Assert.Equal("Today\nToday\n", harness.Output); // one per host, final newline kept
   }

   // Changelog 2.12.0: --raw writes unmodified stdout, for piping. --primary loads the config before
   // the exec command itself starts.
   [Fact]
   public async Task ExecRawReportsAMissingConfigOnStderr()
   {
      using var harness = new CliTestHarness(deployYml: null);

      var exitCode = await harness.Run("server", "exec", "--raw", "--primary", "date");

      Assert.Equal(1, exitCode);
      Assert.Equal("", harness.Output);
      Assert.Contains("Configuration file not found", harness.ErrorOutput);
   }

   // Changelog 2.12.0: --raw writes unmodified stdout, for piping, so error text must not join it.
   [Fact]
   public async Task FailedExecRawReportsOnStderrAndLeavesStdoutEmpty()
   {
      using var harness = new CliTestHarness();
      harness.RespondTo("cat backup.gz", "", exitCode: 1, stderr: "cat: can't open 'backup.gz': No such file or directory");

      var exitCode = await harness.Run("server", "exec", "--raw", "cat backup.gz");

      Assert.Equal(1, exitCode);
      Assert.Equal("", harness.Output);
      Assert.Contains("can't open 'backup.gz'", harness.ErrorOutput);
      Assert.Contains("kamal.failure_class=generic", harness.ErrorOutput);
   }

   [Fact]
   public async Task ExecRawIsIncompatibleWithInteractive()
   {
      using var harness = new CliTestHarness();

      var exitCode = await harness.Run("server", "exec", "date", "--raw", "--interactive");

      Assert.Equal(1, exitCode);
      Assert.Contains("Raw is not compatible with interactive", harness.ErrorOutput);
   }
}
