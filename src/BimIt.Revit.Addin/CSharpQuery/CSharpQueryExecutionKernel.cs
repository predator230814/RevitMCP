using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Autodesk.Revit.DB;
using BimIt.Revit.Compiler;

namespace BimIt.Revit.Addin.CSharpQuery;

internal readonly record struct CSharpQueryExecutionEvidence(
    CSharpQueryExecution Result,
    WeakReference? LoadContext);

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
        return ExecuteCollectible(assemblyBytes, document, elementRef, loopCharges, observer);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CSharpQueryExecutionEvidence ExecuteCollectible(
        byte[] assemblyBytes,
        Document? document,
        Func<Element, string> elementRef,
        int loopCharges,
        CSharpQueryExecutionObserver? observer)
    {
        var context = new GeneratedQueryLoadContext();
        var reference = new WeakReference(context, trackResurrection: false);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var copied = Invoke(context, assemblyBytes, document, elementRef, loopCharges, observer);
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
        int loopCharges,
        CSharpQueryExecutionObserver? observer)
    {
        Assembly assembly;
        MethodInfo method;
        try
        {
            assembly = context.LoadGenerated(assemblyBytes);
            method = ResolveEntry(assembly);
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
            value = method.Invoke(null, [document, elementRef, (Action)budget.Charge]);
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

    private static MethodInfo ResolveEntry(Assembly assembly)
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
            || parameters.Length != 3
            || parameters[0].ParameterType != typeof(Document)
            || parameters[1].ParameterType != typeof(Func<Element, string>)
            || parameters[2].ParameterType != typeof(Action))
        {
            throw new CSharpQueryShapeException();
        }

        return method;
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
