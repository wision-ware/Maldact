using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using FluentAssertions;
using Maldact.Backend.Diagnostics;
using Maldact.Backend.Server;
using Maldact.Backend.Server.ControlProtocol;
using Maldact.Backend.Server.ControlProtocol.Responses;
using Maldact.Backend.Server.Streaming;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;
using Maldact.Core.Server.Authentication;

namespace Maldact.Tests.BackendTests.ServerTests.ControlProtocolTests;

/// <summary>Tests <see cref="CommandRouter"/>.</summary>
public class CommandRouterTests
{
    [Fact]
    public async Task ExecuteAsync_NullContext_ThrowsArgumentNullException()
    {
        // arrange
        var router = new CommandRouter();

        // act & assert
        await FluentActions.Invoking(() => router.ExecuteAsync("status", null!))
            .Should().ThrowAsync<ArgumentNullException>();
    }

    /// <summary>Checks that a session can be garbage collected after the router has cached a parser for it.</summary>
    [Fact]
    public void CommandRouter_DoesNotLeakMemory_WhenSessionsDisconnect()
    {
        // arrange
        var router = new CommandRouter();
        
        // in a separate method, so that no local variable keeps the session alive
        var (weakSession, weakRouter) = ExecuteAndCaptureWeakReferences(router);

        // act
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        // assert
        weakSession.IsAlive.Should().BeFalse("the session context should have been garbage collected.");
        
        // the cached parser is released together with the session, because it is only stored
        // in a ConditionalWeakTable with the session as the key
    }

    /// <summary>Checks that concurrent commands of one session do not mix up their output.</summary>
    [Fact]
    public async Task ExecuteAsync_ConcurrentInvocations_MaintainsThreadSafety()
    {
        // arrange
        var router = new CommandRouter();
        var context = CreateDummySession();
        
        // act
        var task1 = router.ExecuteAsync("--help", context);
        var task2 = router.ExecuteAsync("--help", context);

        var results = await Task.WhenAll(task1, task2);

        // assert
        results.Should().HaveCount(2);
        results[0].ResponseType.Should().NotBe(CommandResponse.Type.Error);
        results[1].ResponseType.Should().NotBe(CommandResponse.Type.Error);
    }
    
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (WeakReference session, WeakReference router) ExecuteAndCaptureWeakReferences(CommandRouter router)
    {
        var context = CreateDummySession();
        
        // makes the router create and cache a parser
        _ = router.ExecuteAsync("--help", context).GetAwaiter().GetResult();
        
        return (new WeakReference(context), new WeakReference(router));
    }

    private static SessionContext CreateDummySession()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest("CN=MaldactTest", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var transient = req.CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));
        var cert = new X509Certificate2(transient.Export(X509ContentType.Pfx));

        var manager = new StreamingManager(listener, new StubInferenceFactory(), cert);

        SessionContext.SlotTryGetter getter = (AccessPass p, out StreamingSlot? s) => { s = null; return false; };
        SessionContext.SlotTryBooker booker = (AccessPass p, out StreamingSlot? s) => { s = null; return false; };
        Func<ServerDiagnosticMetrics?> diag = () => null;
        var cts = new CancellationTokenSource();

        return new SessionContext(new StubAuthenticator(), manager, getter, booker, diag, cts);
    }

    private class StubAuthenticator : IAuthenticator { public bool Authenticate(AuthToken token, out AccessPass? pass) { pass = null; return false; } }
    private class StubInferenceFactory : IInferenceEngineFactory { public IInferenceEngine Create(StreamTime sessionStartTime) => throw new NotImplementedException(); }
}