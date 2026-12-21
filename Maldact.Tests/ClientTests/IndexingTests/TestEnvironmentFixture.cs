using Maldact.Client.Indexing;

namespace Maldact.Tests.ClientTests.IndexingTests;

/// <summary>Redirects the configuration index to a temporary directory.</summary>
public sealed class TestEnvironmentFixture : IDisposable
{
    /// <summary>The temporary directory.</summary>
    public string TestDirectory { get; }

    /// <summary>Creates the directory and redirects the index to it.</summary>
    public TestEnvironmentFixture()
    {
        TestDirectory = Path.Combine(Path.GetTempPath(), "Maldact_Test_Sandbox", Guid.NewGuid().ToString());
        Directory.CreateDirectory(TestDirectory);
        
        IndexingInvariantManager.OverrideSandboxPath(TestDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(TestDirectory))
        {
            try
            {
                Directory.Delete(TestDirectory, recursive: true);
            }
            catch
            {
                // another test may still hold a file open
            }
        }
    }
}