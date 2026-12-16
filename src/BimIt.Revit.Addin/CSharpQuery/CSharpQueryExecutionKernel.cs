using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Autodesk.Revit.DB;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Addin.WorkingSets;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.CSharpQuery;

internal readonly record struct CSharpQueryExecutionEvidence(
    CSharpQueryExecution Result,
    WeakReference? LoadContext);

/// <summary>
/// ADR-0030 and ADR-0033 trusted execution context for generated write: native Revit objects that the trusted
/// Addin resolved from the frozen intent snapshot. CAP-0020 read never receives it.
/// </summary>
internal sealed class GeneratedWriteExecutionInputs
{
    public GeneratedWriteExecutionInputs(
        IReadOnlyList<Element> selectedElements,
        View activeView,
        IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> linkedSelection)
    {
        ArgumentNullException.ThrowIfNull(selectedElements);
        ArgumentNullException.ThrowIfNull(activeView);
        ArgumentNullException.ThrowIfNull(linkedSelection);
        SelectedElements = selectedElements;
        ActiveView = activeView;
        LinkedSelection = linkedSelection;
    }

    public IReadOnlyList<Element> SelectedElements { get; }

    public View ActiveView { get; }

    /// <summary>Whole linked elements with their host link instance, in snapshot order. Never merged into <see cref="SelectedElements"/>.</summary>
    public IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> LinkedSelection { get; }
}

internal static class CSharpQueryExecutionKernel
{
    /// <summary>
    /// <paramref name="loopCharges"/> is the cooperative loop budget of the caller's capability.
    /// CAP-0020 and the generated C# write pass different limits.
    /// </summary>
    public static CSharpQueryExecutionEvidence Execute(
        byte[] assemblyBytes,
        Document? document,
        Func<Element, string> elementRef,
        int loopCharges,
        CSharpQueryExecutionObserver? observer = null)
    {
        ArgumentNullException.ThrowIfNull(assemblyBytes);
        ArgumentNullException.ThrowIfNull(elementRef);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(loopCharges);
        return ExecuteCollectible(assemblyBytes, document, elementRef, null, null, loopCharges, observer);
    }

    /// <summary>
    /// CAP-0020 read policy 6 entry contract (ADR-0032): <c>(doc, elementRef, linkedElementRef, charge)</c>.
    /// Only an assembly with exactly that shape runs here. A policy 3 read assembly and a write assembly are rejected.
    /// </summary>
    public static CSharpQueryExecutionEvidence ExecuteLinkedRead(
        byte[] assemblyBytes,
        Document? document,
        Func<Element, string> elementRef,
        Func<RevitLinkInstance, Element, string> linkedElementRef,
        int loopCharges,
        CSharpQueryExecutionObserver? observer = null)
    {
        ArgumentNullException.ThrowIfNull(assemblyBytes);
        ArgumentNullException.ThrowIfNull(elementRef);
        ArgumentNullException.ThrowIfNull(linkedElementRef);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(loopCharges);
        return ExecuteCollectible(assemblyBytes, document, elementRef, linkedElementRef, null, loopCharges, observer);
    }

    /// <summary>
    /// Generated write entry contract (write policy 7):
    /// <c>(doc, elementRef, selectedElements, activeView, linkedSelection, charge)</c>. A read-shaped assembly is
    /// rejected here, and a write-shaped assembly is rejected by <see cref="Execute"/>.
    /// </summary>
    public static CSharpQueryExecutionEvidence ExecuteWrite(
        byte[] assemblyBytes,
        Document? document,
        Func<Element, string> elementRef,
        GeneratedWriteExecutionInputs inputs,
        int loopCharges,
        CSharpQueryExecutionObserver? observer = null)
    {
        ArgumentNullException.ThrowIfNull(assemblyBytes);
        ArgumentNullException.ThrowIfNull(elementRef);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(loopCharges);
        return ExecuteCollectible(assemblyBytes, document, elementRef, null, inputs, loopCharges, observer);
    }

    /// <summary>
    /// Working-set read policy 8. Policy 3, policy 6 and write policy 7 keep their own entry points.
    /// The stage is discarded by the caller unless publication succeeds.
    /// </summary>
    public static WorkingSetKernelEvidence ExecuteWorkingSet(
        byte[] assemblyBytes,
        Document document,
        Func<Element, string> elementRef,
        Func<RevitLinkInstance, Element, string> linkedElementRef,
        IReadOnlyList<Element> capturedHost,
        IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> capturedLinked,
        LinkedElementResolver resolver,
        int loopCharges)
    {
        ArgumentNullException.ThrowIfNull(assemblyBytes);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(elementRef);
        ArgumentNullException.ThrowIfNull(linkedElementRef);
        ArgumentNullException.ThrowIfNull(capturedHost);
        ArgumentNullException.ThrowIfNull(capturedLinked);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(loopCharges);
        return InvokeWorkingSet(
            assemblyBytes,
            document,
            elementRef,
            linkedElementRef,
            capturedHost,
            capturedLinked,
            resolver,
            loopCharges);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WorkingSetKernelEvidence InvokeWorkingSet(
        byte[] assemblyBytes,
        Document document,
        Func<Element, string> elementRef,
        Func<RevitLinkInstance, Element, string> linkedElementRef,
        IReadOnlyList<Element> capturedHost,
        IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> capturedLinked,
        LinkedElementResolver resolver,
        int loopCharges)
    {
        var context = new GeneratedQueryLoadContext();
        var reference = new WeakReference(context, trackResurrection: false);
        var started = Stopwatch.GetTimestamp();
        var stage = new WorkingSetCaptureStage();
        try
        {
            var assembly = context.LoadGenerated(assemblyBytes);
            var method = ResolveEntry(assembly, EntryShape.WorkingSet);
            var budget = new CSharpQueryBudget(loopCharges);
            Action<IEnumerable<Element>?, IEnumerable<(RevitLinkInstance LinkInstance, Element Element)>?> capture = (host, linked) =>
                stage.Capture(ProjectHost(document, host), ProjectLinked(document, linked), budget.Charge, resolver);
            object? value;
            try
            {
                value = method.Invoke(
                    null,
                    [document, elementRef, linkedElementRef, capturedHost, capturedLinked, capture, (Action)budget.Charge]);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is CSharpQueryBudgetExceededException)
            {
                return new WorkingSetKernelEvidence(
                    CSharpQueryExecution.Failed(CSharpQueryCodes.BudgetExceeded, null, Elapsed(started)),
                    stage,
                    reference);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is WorkingSetCaptureException captureFailure)
            {
                return new WorkingSetKernelEvidence(
                    CSharpQueryExecution.Failed(captureFailure.Code, captureFailure.Reason, Elapsed(started)),
                    stage,
                    reference);
            }
            catch (TargetInvocationException)
            {
                return new WorkingSetKernelEvidence(
                    CSharpQueryExecution.Failed(CSharpQueryCodes.ExecutionFailed, null, Elapsed(started)),
                    stage,
                    reference);
            }

            if (stage.Rejected)
            {
                return new WorkingSetKernelEvidence(
                    CSharpQueryExecution.Failed(WorkingSetCodes.MemberRejected, stage.Reason, Elapsed(started)),
                    stage,
                    reference);
            }

            var copied = CSharpQueryResultCopier.Copy(value, assembly);
            return new WorkingSetKernelEvidence(
                CSharpQueryExecution.Succeeded(copied, Elapsed(started)),
                stage,
                reference);
        }
        catch (CSharpQueryCopyException ex)
        {
            return new WorkingSetKernelEvidence(
                CSharpQueryExecution.Failed(ex.Code, null, Elapsed(started)),
                stage,
                reference);
        }
        catch (CSharpQueryShapeException)
        {
            return new WorkingSetKernelEvidence(
                CSharpQueryExecution.Failed(CSharpQueryCodes.ExecutionFailed, null, Elapsed(started)),
                stage,
                reference);
        }
        catch (Exception)
        {
            return new WorkingSetKernelEvidence(
                CSharpQueryExecution.Failed(CSharpQueryCodes.ExecutionFailed, null, Elapsed(started)),
                stage,
                reference);
        }
        finally
        {
            context.Unload();
        }
    }

    private static IEnumerable<WorkingSetHostVisit>? ProjectHost(Document document, IEnumerable<Element>? host)
    {
        if (host is null)
        {
            return null;
        }

        return host.Select(element =>
        {
            if (element is null)
            {
                return WorkingSetHostVisit.Null;
            }

            try
            {
                var valid = element.IsValidObject;
                return new WorkingSetHostVisit(
                    valid,
                    valid ? element.UniqueId : null,
                    valid && document.Equals(element.Document));
            }
            catch (Exception)
            {
                return WorkingSetHostVisit.Null;
            }
        });
    }

    private static IEnumerable<LinkedPairFacts>? ProjectLinked(
        Document document,
        IEnumerable<(RevitLinkInstance LinkInstance, Element Element)>? linked)
    {
        if (linked is null)
        {
            return null;
        }

        return linked.Select(pair =>
        {
            try
            {
                var instance = pair.LinkInstance;
                var element = pair.Element;
                var valid = instance is not null && element is not null && instance.IsValidObject && element.IsValidObject;
                var inHost = valid && document.Equals(instance!.Document);
                var linkDocument = inHost ? instance!.GetLinkDocument() : null;
                var uniqueId = valid ? element!.UniqueId : null;
                var inLinked = linkDocument is not null && linkDocument.Equals(element!.Document);
                var kind = inLinked && !string.IsNullOrEmpty(uniqueId)
                    ? RevitLinkedModelProbe.Classify(linkDocument, element!, uniqueId)
                    : LinkedElementKind.NotFound;
                return new LinkedPairFacts(valid, inHost, linkDocument is not null, inLinked, kind, instance?.UniqueId, uniqueId);
            }
            catch (Exception)
            {
                return new LinkedPairFacts(false, false, false, false, LinkedElementKind.NotFound, null, null);
            }
        });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CSharpQueryExecutionEvidence ExecuteCollectible(
        byte[] assemblyBytes,
        Document? document,
        Func<Element, string> elementRef,
        Delegate? linkedElementRef,
        GeneratedWriteExecutionInputs? inputs,
        int loopCharges,
        CSharpQueryExecutionObserver? observer)
    {
        var context = new GeneratedQueryLoadContext();
        var reference = new WeakReference(context, trackResurrection: false);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var copied = Invoke(context, assemblyBytes, document, elementRef, linkedElementRef, inputs, loopCharges, observer);
            return new CSharpQueryExecutionEvidence(
                CSharpQueryExecution.Succeeded(copied, Elapsed(started)),
                reference);
        }
        catch (CSharpQueryBudgetExceededException)
        {
            return Failed(CSharpQueryCodes.BudgetExceeded, null, started, reference);
        }
        catch (CSharpQueryCopyException ex)
        {
            observer?.Fail(CSharpQueryExecutionObserver.ResultPhase, ex);
            return Failed(ex.Code, null, started, reference);
        }
        catch (Exception ex)
        {
            observer?.Fail(CSharpQueryExecutionObserver.ExecutePhase, ex);
            return Failed(CSharpQueryCodes.ExecutionFailed, null, started, reference);
        }
        finally
        {
            context.Unload();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CSharpQueryCopiedResult Invoke(
        GeneratedQueryLoadContext context,
        byte[] assemblyBytes,
        Document? document,
        Func<Element, string> elementRef,
        Delegate? linkedElementRef,
        GeneratedWriteExecutionInputs? inputs,
        int loopCharges,
        CSharpQueryExecutionObserver? observer)
    {
        Assembly assembly;
        MethodInfo method;
        try
        {
            assembly = context.LoadGenerated(assemblyBytes);
            method = ResolveEntry(assembly, inputs is not null ? EntryShape.Write : linkedElementRef is not null ? EntryShape.LinkedRead : EntryShape.Read);
        }
        catch (CSharpQueryShapeException ex)
        {
            observer?.Fail(CSharpQueryExecutionObserver.LoadPhase, ex);
            throw;
        }
        catch (Exception ex)
        {
            observer?.Fail(CSharpQueryExecutionObserver.LoadPhase, ex);
            throw new CSharpQueryShapeException();
        }

        var budget = new CSharpQueryBudget(loopCharges);
        if (observer is not null)
        {
            observer.Loaded = true;
            observer.EntryInvoked = true;
            observer.LoopBudget = budget.Limit;
        }

        var entered = Stopwatch.GetTimestamp();
        object? value;
        try
        {
            object?[] arguments = inputs is not null
                ? [document, elementRef, inputs.SelectedElements, inputs.ActiveView, inputs.LinkedSelection, (Action)budget.Charge]
                : linkedElementRef is not null
                    ? [document, elementRef, linkedElementRef, (Action)budget.Charge]
                    : [document, elementRef, (Action)budget.Charge];
            value = method.Invoke(null, arguments);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is CSharpQueryBudgetExceededException exceeded)
        {
            if (observer is not null)
            {
                observer.LoopBudgetExceeded = true;
                observer.Fail(CSharpQueryExecutionObserver.ExecutePhase, exceeded);
            }

            throw new CSharpQueryBudgetExceededException(budget.Limit);
        }
        catch (TargetInvocationException ex)
        {
            observer?.Fail(CSharpQueryExecutionObserver.ExecutePhase, ex.InnerException ?? ex);
            throw new CSharpQueryShapeException();
        }
        finally
        {
            if (observer is not null)
            {
                observer.LoopCharges = budget.Used;
                observer.EntryMilliseconds = (long)Stopwatch.GetElapsedTime(entered).TotalMilliseconds;
            }
        }

        if (observer is not null)
        {
            observer.EntryReturned = true;
        }

        return CSharpQueryResultCopier.Copy(value, assembly);
    }

    private enum EntryShape
    {
        Read,
        LinkedRead,
        Write,
        WorkingSet,
    }

    private static MethodInfo ResolveEntry(Assembly assembly, EntryShape shape)
    {
        var type = assembly.GetType(
            CompilerProtocol.GeneratedNamespace + "." + CompilerProtocol.GeneratedTypeName,
            throwOnError: false);
        if (type is null || !type.IsPublic)
        {
            throw new CSharpQueryShapeException();
        }

        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        if (methods.Length != 1)
        {
            throw new CSharpQueryShapeException();
        }

        var method = methods[0];
        var parameters = method.GetParameters();
        if (method.Name != CompilerProtocol.GeneratedMethodName
            || method.ReturnType != typeof(object)
            || !(shape switch
            {
                EntryShape.Write => IsWriteShape(parameters),
                EntryShape.LinkedRead => IsLinkedReadShape(parameters),
                EntryShape.WorkingSet => IsWorkingSetShape(parameters),
                _ => IsReadShape(parameters),
            }))
        {
            throw new CSharpQueryShapeException();
        }

        return method;
    }

    private static bool IsReadShape(ParameterInfo[] parameters)
    {
        return parameters.Length == 3
            && parameters[0].ParameterType == typeof(Document)
            && parameters[1].ParameterType == typeof(Func<Element, string>)
            && parameters[2].ParameterType == typeof(Action);
    }

    // Kept out of line: only a policy 6 call loads RevitLinkInstance. Policy 3 and write paths never touch it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsLinkedReadShape(ParameterInfo[] parameters)
    {
        return parameters.Length == 4
            && parameters[0].ParameterType == typeof(Document)
            && parameters[1].ParameterType == typeof(Func<Element, string>)
            && parameters[2].ParameterType == typeof(Func<RevitLinkInstance, Element, string>)
            && parameters[2].Name == CompilerProtocol.LinkedElementRefIdentifier
            && parameters[3].ParameterType == typeof(Action);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsWorkingSetShape(ParameterInfo[] parameters)
    {
        return parameters.Length == 7
            && parameters[0].ParameterType == typeof(Document)
            && parameters[1].ParameterType == typeof(Func<Element, string>)
            && parameters[2].ParameterType == typeof(Func<RevitLinkInstance, Element, string>)
            && parameters[2].Name == CompilerProtocol.LinkedElementRefIdentifier
            && parameters[3].ParameterType == typeof(IReadOnlyList<Element>)
            && parameters[3].Name == CompilerProtocol.CapturedHostIdentifier
            && parameters[4].ParameterType == typeof(IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)>)
            && parameters[4].Name == CompilerProtocol.CapturedLinkedIdentifier
            && parameters[5].ParameterType == typeof(Action<IEnumerable<Element>, IEnumerable<(RevitLinkInstance, Element)>>)
            && parameters[5].Name == CompilerProtocol.CaptureMembersIdentifier
            && parameters[6].ParameterType == typeof(Action);
    }

    private static bool IsWriteShape(ParameterInfo[] parameters)
    {
        return parameters.Length == 6
            && parameters[0].ParameterType == typeof(Document)
            && parameters[1].ParameterType == typeof(Func<Element, string>)
            && parameters[2].ParameterType == typeof(IReadOnlyList<Element>)
            && parameters[2].Name == CompilerProtocol.SelectedElementsIdentifier
            && parameters[3].ParameterType == typeof(View)
            && parameters[3].Name == CompilerProtocol.ActiveViewIdentifier
            && parameters[4].ParameterType == typeof(IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)>)
            && parameters[4].Name == CompilerProtocol.LinkedSelectionIdentifier
            && parameters[5].ParameterType == typeof(Action);
    }

    private static CSharpQueryExecutionEvidence Failed(string code, string? reason, long started, WeakReference reference)
    {
        return new CSharpQueryExecutionEvidence(
            CSharpQueryExecution.Failed(code, reason, Elapsed(started)),
            reference);
    }

    private static int Elapsed(long started)
    {
        var milliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (milliseconds <= 0)
        {
            return 0;
        }

        return milliseconds >= int.MaxValue ? int.MaxValue : (int)milliseconds;
    }

    internal readonly record struct WorkingSetKernelEvidence(
        CSharpQueryExecution Execution,
        WorkingSetCaptureStage Stage,
        WeakReference? LoadContext);

    private sealed class CSharpQueryShapeException : Exception
    {
        public CSharpQueryShapeException()
            : base("The generated assembly does not expose the expected entry point.")
        {
        }
    }
}
