using Kamal.Configuration;
using Kamal.Execution;
using static Kamal.Tests.Configuration.TestConfig;
using Cfg = System.Collections.Generic.OrderedDictionary<string, object?>;

namespace Kamal.Tests.Execution;

[Collection("kamal-config")]
public class SshPortForwardingTests
{
   // Intent: a deploy with a local registry pulls through the tunnel also where localhost resolves
   // to ::1 before 127.0.0.1. A "localhost" target fails this test only on such a machine.
   [Fact]
   public void TunnelLeadsToTheAddressTheLocalRegistryIsPublishedOn()
   {
      var config = new KamalConfiguration(new Cfg
      {
         ["service"] = "app",
         ["image"] = "dhh/app",
         ["registry"] = new Cfg { ["server"] = "localhost:5000" },
         ["builder"] = new Cfg { ["arch"] = "amd64" },
         ["servers"] = L("1.1.1.1")
      });
      var dockerRun = new Kamal.Commands.Registry(config).Setup();
      var publishedOn = (string)dockerRun[Array.IndexOf(dockerRun, "-p") + 1];

      using var forwardedPort = SshPortForwarding.NewForwardedPort(config.Registry.LocalPort!.Value);

      Assert.Equal(publishedOn, $"{forwardedPort.Host}:{forwardedPort.Port}:5000");
   }
}
