using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.Execution;
using BimIt.Revit.Addin.Identity;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Bridge;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.WorkingSets;

/// <summary>
/// D.1.0b.1 capture and reuse. Does not read or write the selection and does not open a transaction.
/// </summary>
internal sealed class RevitCaptureWorkingSetService : IRevitCaptureWorkingSetService, IRevitDropWorkingSetService
{
    private readonly CSharpQueryEnablementStore _enablement;
    private readonly CSharpQueryCompilationService _compiler;
    private readonly RevitExecutionDispatcher _dispatcher;
    private readonly OpenDocumentIdentityService _identity;
    private readonly WorkingSetRegistry _registry;

    public RevitCaptureWorkingSetService(
        CSharpQueryEnablementStore enablement,
        CSharpQueryCompilationService compiler,
        RevitExecutionDispatcher dispatcher,
        OpenDocumentIdentityService identity,
        WorkingSetRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(enablement);
        ArgumentNullException.ThrowIfNull(compiler);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(registry);
        _enablement = enablement;
        _compiler = compiler;
        _dispatcher = dispatcher;
        _identity = identity;
        _registry = registry;
    }

    public Task<DropWorkingSetResult> DropWorkingSetAsync(DropWorkingSetRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.ExtensionData is { Count: > 0 })
        {
            throw Reject(WorkingSetCodes.NotFound, null, null);
        }

        var code = _registry.Drop(request.SessionToken, request.DocumentId, request.SetId);
        if (code != WorkingSetRegistry.Ok)
        {
            throw Reject(code, null, null);
        }
        return Task.FromResult(new DropWorkingSetResult { Dropped = true });
    }

    public Task<OpenWorkingSetSessionResult> OpenWorkingSetSessionAsync(
        OpenWorkingSetSessionRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request?.ExtensionData is { Count: > 0 })
        {
            throw new BridgeException(WorkingSetCodes.NotFound, WorkingSetCodes.NotFoundMessage);
        }

        var issued = _registry.Issue();
        if (!issued.Issued || issued.Token is null)
        {
            throw Reject(issued.Code, null, null);
        }

        return Task.FromResult(new OpenWorkingSetSessionResult { SessionToken = issued.Token });
    }

    public async Task<CaptureWorkingSetResult> CaptureWorkingSetAsync(
        CaptureWorkingSetRequest request,
        CancellationToken cancellationToken)
    {
        if (!_enablement.IsEnabled())
        {
            throw new BridgeException("CSHARP_QUERY_DISABLED", "The C# query could not be completed.");
        }

        if (!TryValidate(request, out var documentId, out var source, out var sourceSetId))
        {
            throw new BridgeException("INVALID_CSHARP_QUERY", "The C# query could not be completed.");
        }

        if (!WorkingSetRegistry.IsSessionToken(request.SessionToken)
            || (!string.IsNullOrWhiteSpace(request.SourceSetId) && !WorkingSetRegistry.IsSetId(request.SourceSetId)))
        {
            throw new BridgeException(WorkingSetCodes.NotFound, WorkingSetCodes.NotFoundMessage);
        }

        var admission = _registry.Enter(request.SessionToken, documentId);
        if (!admission.Accepted || admission.Flight is null)
        {
            throw Reject(admission.Code, null, null);
        }

        try
        {
            return await CaptureAdmittedAsync(documentId, source, sourceSetId, request.SessionToken!, admission.Flight, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _registry.Leave(admission.Flight);
        }
    }

    private async Task<CaptureWorkingSetResult> CaptureAdmittedAsync(
        string documentId,
        string source,
        string? sourceSetId,
        string token,
        WorkingSetFlight flight,
        CancellationToken cancellationToken)
    {
        var compilation = _compiler.CompileWorkingSet(source);
        if (!compilation.Success || compilation.Pe is null)
        {
            throw new BridgeException(
                string.IsNullOrWhiteSpace(compilation.Code) ? "CSHARP_QUERY_COMPILER_FAILED" : compilation.Code,
                "The C# query could not be completed.");
        }

        var outcome = await _dispatcher.EnqueueAsync(
            application => ExecuteNow(application, documentId, sourceSetId, token, compilation, flight),
            cancellationToken).ConfigureAwait(false);
        if (outcome.Result is not null)
        {
            return outcome.Result;
        }

        throw Reject(outcome.Code!, outcome.Reason, outcome.FailingCount);
    }

    public Task<bool> ReleaseWorkingSetsAsync(ReleaseWorkingSetsRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _registry.Release(request?.SessionToken);
        return Task.FromResult(true);
    }

    private CaptureOutcome ExecuteNow(
        UIApplication application,
        string documentId,
        string? sourceSetId,
        string token,
        CSharpQueryCompilation compilation,
        WorkingSetFlight flight)
    {
        var decision = CSharpQueryDocumentGate.Decide(Observe(application, documentId, compilation));
        if (!decision.Accepted)
        {
            return CaptureOutcome.Fail(decision.Code!, decision.Reason, null);
        }

        var host = application.ActiveUIDocument!.Document;
        var resolver = new LinkedElementResolver(LinkedHandleRegistry.Shared, new RevitLinkedModelProbe(host, documentId));
        IReadOnlyList<Element> capturedHost = [];
        IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> capturedLinked = [];
        if (!string.IsNullOrWhiteSpace(sourceSetId))
        {
            var read = _registry.Read(token, documentId, sourceSetId);
            if (!read.Found)
            {
                return CaptureOutcome.Fail(read.Code, null, null);
            }

            var stale = WorkingSetReuseGuard.Reject(
                read.HostMembers,
                read.LinkedMembers,
                member => HostElement(host, member) is not null,
                resolver);
            if (stale is not null)
            {
                return CaptureOutcome.Fail(WorkingSetCodes.Stale, stale.Value.Reason, stale.Value.FailingCount);
            }

            var materialized = Materialize(host, read.HostMembers, read.LinkedMembers, resolver);
            if (materialized.Failure is not null)
            {
                return materialized.Failure;
            }

            capturedHost = materialized.Host;
            capturedLinked = materialized.Linked;
        }

        var evidence = CSharpQueryExecutionKernel.ExecuteWorkingSet(
            compilation.Pe!,
            host,
            CSharpQueryElementRef.ForHost(host),
            LinkedElementRefHelper.Create(host, documentId),
            capturedHost,
            capturedLinked,
            resolver,
            CSharpQueryLimits.LoopCharges);
        var execution = evidence.Execution.WithCompilation(compilation);
        if (!execution.Success || string.IsNullOrWhiteSpace(execution.ResultJson))
        {
            var failing = execution.Code == WorkingSetCodes.MemberRejected ? evidence.Stage.FailingCount : (int?)null;
            return CaptureOutcome.Fail(
                string.IsNullOrWhiteSpace(execution.Code) ? CSharpQueryCodes.ExecutionFailed : execution.Code,
                execution.Reason ?? evidence.Stage.Reason,
                failing);
        }

        var finish = _registry.Finish(
            token,
            documentId,
            sourceSetId,
            evidence.Stage.Invoked,
            evidence.Stage.HostMembers,
            evidence.Stage.LinkedMembers,
            flight);
        if (!finish.Succeeded)
        {
            return CaptureOutcome.Fail(finish.Code, null, null);
        }

        using var document = JsonDocument.Parse(execution.ResultJson);
        return CaptureOutcome.Ok(new CaptureWorkingSetResult
        {
            Result = document.RootElement.Clone(),
            SourceSha256 = execution.SourceSha256,
            CacheKey = execution.CacheKey,
            PolicyVersion = CompilerProtocol.WorkingSetReadPolicyVersion,
            RevitApi = new RunCSharpQueryApiIdentity
            {
                Name = execution.ApiName ?? "",
                Version = execution.ApiVersion ?? ""
            },
            CompileOutcome = execution.CompileOutcome,
            DurationMs = execution.DurationMilliseconds,
            ResultCharacters = execution.ResultCharacters,
            WorkingSet = finish.WorkingSet,
            SourceSet = finish.SourceSet
        });
    }

    private static Materialized Materialize(
        Document host,
        IReadOnlyList<string> hostMembers,
        IReadOnlyList<string> linkedMembers,
        LinkedElementResolver resolver)
    {
        var hosts = new List<Element>(hostMembers.Count);
        foreach (var member in hostMembers)
        {
            var element = HostElement(host, member);
            if (element is null)
            {
                return Materialized.Stale("host_element_not_found", 1);
            }

            hosts.Add(element);
        }

        var linked = new List<(RevitLinkInstance LinkInstance, Element Element)>(linkedMembers.Count);
        foreach (var member in linkedMembers)
        {
            var resolution = resolver.Resolve(member);
            if (resolution.Outcome != LinkedResolveOutcome.Resolved)
            {
                return Materialized.Stale(WorkingSetReuseGuard.Reason(resolution.Outcome), 1);
            }

            if (host.GetElement(resolution.LinkInstanceUniqueId) is not RevitLinkInstance instance
                || instance.GetLinkDocument() is not Document linkDocument)
            {
                return Materialized.Stale("link_not_found", 1);
            }

            var element = linkDocument.GetElement(resolution.LinkedElementUniqueId);
            if (element is null || !element.IsValidObject || !linkDocument.Equals(element.Document))
            {
                return Materialized.Stale("linked_element_not_found", 1);
            }

            linked.Add((instance, element));
        }

        return new Materialized(hosts, linked, null);
    }

    private static Element? HostElement(Document host, string uniqueId)
    {
        try
        {
            var element = host.GetElement(uniqueId);
            if (element is null || !element.IsValidObject || !host.Equals(element.Document))
            {
                return null;
            }

            return element;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private CSharpQueryDocumentObservation Observe(UIApplication application, string documentId, CSharpQueryCompilation compilation)
    {
        var uiDocument = application.ActiveUIDocument;
        var document = uiDocument?.Document;
        if (uiDocument is null || document is null)
        {
            return CSharpQueryDocumentObservation.None;
        }

        var family = document.IsFamilyDocument;
        var matches = false;
        if (!family)
        {
            try
            {
                matches = string.Equals(_identity.GetId(document), documentId, StringComparison.Ordinal);
            }
            catch (Exception)
            {
                matches = false;
            }
        }

        var apiMatches = false;
        if (compilation.Api is not null && compilation.Api.IsSupportedApiIdentity)
        {
            try
            {
                var location = typeof(Document).Assembly.Location;
                apiMatches = !string.IsNullOrWhiteSpace(location)
                    && RevitApiIdentity.FromFile(location).Matches(compilation.Api);
            }
            catch (Exception)
            {
                apiMatches = false;
            }
        }

        return new CSharpQueryDocumentObservation(true, family, matches, document.IsModifiable, apiMatches);
    }

    private static bool TryValidate(
        CaptureWorkingSetRequest? request,
        out string documentId,
        out string source,
        out string? sourceSetId)
    {
        documentId = "";
        source = "";
        sourceSetId = null;
        if (request is null || request.ExtensionData is { Count: > 0 })
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(request.DocumentId)
            || string.IsNullOrWhiteSpace(request.Source)
            || request.Source.Length > CompilerProtocol.MaxReadSourceCharacters)
        {
            return false;
        }

        documentId = request.DocumentId;
        source = request.Source;
        sourceSetId = string.IsNullOrWhiteSpace(request.SourceSetId) ? null : request.SourceSetId;
        return true;
    }

    private static BridgeException Reject(string code, string? reason, int? failingCount)
    {
        var message = code switch
        {
            WorkingSetCodes.NotFound => WorkingSetCodes.NotFoundMessage,
            WorkingSetCodes.Expired => WorkingSetCodes.ExpiredMessage,
            WorkingSetCodes.DocumentMismatch => WorkingSetCodes.DocumentMismatchMessage,
            WorkingSetCodes.Capacity => WorkingSetCodes.CapacityMessage,
            WorkingSetCodes.NotBound => WorkingSetCodes.NotBoundMessage,
            WorkingSetCodes.CaptureRepeated => WorkingSetCodes.CaptureRepeatedMessage,
            WorkingSetCodes.MemberRejected => WorkingSetCodes.MemberRejectedMessage,
            WorkingSetCodes.Stale => WorkingSetCodes.StaleMessage,
            WorkingSetCodes.SessionEnded => WorkingSetCodes.NotFoundMessage,
            _ => "The C# query could not be completed."
        };
        if (reason is null && failingCount is null)
        {
            return new BridgeException(code, message);
        }

        return new BridgeException(
            code,
            message,
            JsonSerializer.SerializeToElement(
                new WorkingSetFailureDetails { Reason = reason, FailingCount = failingCount },
                ContractJson.Options));
    }

    private sealed class CaptureOutcome
    {
        private CaptureOutcome(CaptureWorkingSetResult? result, string? code, string? reason, int? failingCount)
        {
            Result = result;
            Code = code;
            Reason = reason;
            FailingCount = failingCount;
        }

        public CaptureWorkingSetResult? Result { get; }

        public string? Code { get; }

        public string? Reason { get; }

        public int? FailingCount { get; }

        public static CaptureOutcome Ok(CaptureWorkingSetResult result) => new(result, null, null, null);

        public static CaptureOutcome Fail(string code, string? reason, int? failingCount) => new(null, code, reason, failingCount);
    }

    private readonly record struct Materialized(
        IReadOnlyList<Element> Host,
        IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> Linked,
        CaptureOutcome? Failure)
    {
        public static Materialized Stale(string reason, int failingCount)
        {
            return new([], [], CaptureOutcome.Fail(WorkingSetCodes.Stale, reason, failingCount));
        }
    }
}
