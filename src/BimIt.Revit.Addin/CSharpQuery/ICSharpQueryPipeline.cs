namespace BimIt.Revit.Addin.CSharpQuery;

internal interface ICSharpQueryCompiler
{
    CSharpQueryCompilation Compile(string source);

    /// <summary>
    /// Compile under CAP-0020 read policy 3 or 6 (ADR-0032). A compiler that does not know the policy fails closed
    /// instead of silently compiling policy 3.
    /// </summary>
    CSharpQueryCompilation Compile(string source, int readPolicyVersion)
    {
        return readPolicyVersion == BimIt.Revit.Compiler.CompilerProtocol.PolicyVersion
            ? Compile(source)
            : throw new NotSupportedException("This compiler does not support the requested read policy.");
    }
}

internal interface ICSharpQueryExecutor
{
    Task<CSharpQueryExecution> ExecuteAsync(
        string documentId,
        CSharpQueryCompilation compilation,
        CancellationToken cancellationToken);
}
