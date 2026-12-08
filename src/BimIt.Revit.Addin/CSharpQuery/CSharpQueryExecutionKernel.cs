using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Autodesk.Revit.DB;
using BimIt.Revit.Compiler;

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

    private sealed class CSharpQueryShapeException : Exception
    {
        public CSharpQueryShapeException()
            : base("The generated assembly does not expose the expected entry point.")
        {
        }
    }
}
