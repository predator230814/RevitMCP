using System.Collections.Immutable;
using BimIt.Revit.Compiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace BimIt.Revit.CompilerHost;

internal static class QueryPolicyAnalyzer
{
    [ThreadStatic]
    private static bool _allowHostMutation;

    private static readonly string[] ForbiddenPrefixes =
    [
        "Autodesk.Revit.UI",
        "Autodesk.Revit.ApplicationServices",
        "System.IO",
        "System.Net",
        "System.Diagnostics",
        "System.Reflection",
        "System.Runtime.InteropServices",
        "System.Runtime.Loader",
        "System.Runtime.CompilerServices.Unsafe",
        "System.Threading",
        "System.Linq.Expressions",
        "System.CodeDom",
        "Microsoft.CodeAnalysis",
        "Microsoft.Win32"
    ];

    private static readonly HashSet<string> ForbiddenBclTypes = new(StringComparer.Ordinal)
    {
        "Environment",
        "Console",
        "GC",
        "AppDomain",
        "Activator"
    };

    private static readonly HashSet<string> ForbiddenRevitTypes = new(StringComparer.Ordinal)
    {
        "Transaction",
        "SubTransaction",
        "TransactionGroup",
        "PrintManager",
        "TransmissionData",
        "ExternalResourceUtils",
        "ExternalResourceServerUtils",
        "ExternalResourceServiceUtils",
        "IExternalResourceServer",
        "WorksharingUtils"
    };

    /// <summary>
    /// Members that reach a cloud service and can create a shared parameter in the host. Matched on the resolved
    /// member symbol (declaring type and name, every overload), so a direct call, a method group, and a delegate
    /// conversion are all denied. Denied for CAP-0020 and CAP-0021. The same names on another type are not affected.
    /// </summary>
    private static readonly Dictionary<string, HashSet<string>> ForbiddenNetworkMembers = new(StringComparer.Ordinal)
    {
        ["Autodesk.Revit.DB.ParameterUtils"] = new(StringComparer.Ordinal)
        {
            "DownloadParameter",
            "DownloadParameterOptions",
            "DownloadCompanyName"
        }
    };

    private static readonly Dictionary<string, HashSet<string>> ForbiddenDeclaredMembers = new(StringComparer.Ordinal)
    {
        ["Autodesk.Revit.DB.Electrical.ElectricalSystem"] = new(StringComparer.Ordinal)
        {
            "AddToCircuit",
            "DisconnectPanel",
            "NewWires",
            "RemoveFromCircuit",
            "SelectPanel",
            "SetCircuitPath"
        },
        ["Autodesk.Revit.DB.MEPSystem"] = new(StringComparer.Ordinal)
        {
            "Add",
            "Remove",
            "DivideSystem"
        },
        ["Autodesk.Revit.DB.ElementSet"] = new(StringComparer.Ordinal)
        {
            "Clear",
            "Erase",
            "Insert"
        }
    };

    private static readonly HashSet<string> ForbiddenEffectMembers = new(StringComparer.Ordinal)
    {
        "Save",
        "SaveAs",
        "SaveAsCloudModel",
        "SaveCloudModel",
        "SaveToProjectAsImage",
        "Close",
        "Export",
        "ExportImage",
        "Import",
        "Link",
        "Print",
        "SynchronizeWithCentral",
        "ReloadLatest",
        "EnableWorksharing",
        "EnableCloudWorksharing",
        "LoadFamily",
        "LoadFamilySymbol",
        "EditFamily",
        "OpenDocumentFile",
        "OpenIFCDocument",
        "OpenSharedParameterFile",
        "ExtractPartAtomFromFamilyFile",
        "Regenerate",
        "PostFailure",
        "PurgeReleasedAPIObjects"
    };

    public static IReadOnlyList<CompilerDiagnostic> Analyze(CSharpCompilation compilation, SyntaxTree tree)
    {
        return AnalyzeCore(compilation, tree);
    }

    /// <summary>
    /// Generated C# write policy, not a production write policy. A transactional change to the host document is allowed.
    /// An effect the preview rollback cannot undo stays denied. There is no method-by-method allow list.
    /// </summary>
    internal static IReadOnlyList<CompilerDiagnostic> AnalyzeGeneratedCSharpWrite(CSharpCompilation compilation, SyntaxTree tree)
    {
        var previous = _allowHostMutation;
        _allowHostMutation = true;
        try
        {
            return AnalyzeCore(compilation, tree);
        }
        finally
        {
            _allowHostMutation = previous;
        }
    }

    private static IReadOnlyList<CompilerDiagnostic> AnalyzeCore(CSharpCompilation compilation, SyntaxTree tree)
    {
        var model = compilation.GetSemanticModel(tree);
        var found = new List<CompilerDiagnostic>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in tree.GetRoot().DescendantNodesAndTokens())
        {
            if (node.IsToken && IsUser(node.AsToken().GetLocation()))
            {
                RejectToken(found, seen, node.AsToken());
            }

            if (node.IsNode)
            {
                RejectNode(found, seen, model, node.AsNode()!);
            }
        }

        return found;
    }

    private static void RejectToken(List<CompilerDiagnostic> found, HashSet<string> seen, SyntaxToken token)
    {
        if (token.IsKind(SyntaxKind.UnsafeKeyword)
            || token.IsKind(SyntaxKind.AsyncKeyword)
            || token.IsKind(SyntaxKind.AwaitKeyword)
            || token.IsKind(SyntaxKind.GotoKeyword)
            || token.IsKind(SyntaxKind.ExternKeyword))
        {
            Add(found, seen, token.GetLocation(), token.Text + " is outside the read-only query policy.");
        }
    }

    private static void RejectNode(List<CompilerDiagnostic> found, HashSet<string> seen, SemanticModel model, SyntaxNode node)
    {
        if (!IsUser(node.GetLocation()) && node is not AnonymousFunctionExpressionSyntax)
        {
            return;
        }

        switch (node)
        {
            case UnsafeStatementSyntax:
            case PointerTypeSyntax:
            case StackAllocArrayCreationExpressionSyntax:
            case FixedStatementSyntax:
            case TryStatementSyntax:
            case CatchClauseSyntax:
            case LockStatementSyntax:
            case GotoStatementSyntax:
            case LabeledStatementSyntax:
            case YieldStatementSyntax:
            case LocalFunctionStatementSyntax:
            case UsingDirectiveSyntax:
                Add(found, seen, node.GetLocation(), SyntaxName(node) + " is outside the read-only query policy.");
                return;
            case AttributeSyntax attribute when IsInterop(attribute.Name.ToString()):
                Add(found, seen, node.GetLocation(), "P/Invoke is outside the read-only query policy.");
                return;
            case AnonymousFunctionExpressionSyntax lambda when ReferencesOwnLocal(model, lambda):
                Add(found, seen, node.GetLocation(), "self-referential delegate is outside the read-only query policy.");
                break;
            case AssignmentExpressionSyntax assignment:
                RejectRevitPropertyWrite(found, seen, model, assignment.Left);
                break;
            case PrefixUnaryExpressionSyntax prefix when prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression):
                RejectRevitPropertyWrite(found, seen, model, prefix.Operand);
                break;
            case PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.PostIncrementExpression) || postfix.IsKind(SyntaxKind.PostDecrementExpression):
                RejectRevitPropertyWrite(found, seen, model, postfix.Operand);
                break;
            case MemberAccessExpressionSyntax or QualifiedNameSyntax or IdentifierNameSyntax:
                CheckText(found, seen, node.ToString(), node.GetLocation());
                break;
        }

        if (model.GetTypeInfo(node).Type is IDynamicTypeSymbol)
        {
            Add(found, seen, node.GetLocation(), "dynamic is outside the read-only query policy.");
        }

        var info = model.GetSymbolInfo(node);
        CheckSymbol(found, seen, info.Symbol, node);
        foreach (var candidate in info.CandidateSymbols)
        {
            CheckSymbol(found, seen, candidate, node);
        }

        CheckSymbol(found, seen, model.GetTypeInfo(node).Type, node);
        if (node is InvocationExpressionSyntax invocation
            && invocation.Expression is MemberAccessExpressionSyntax access
            && IsDeniedEffect(access.Name.Identifier.ValueText))
        {
            Add(found, seen, access.Name.GetLocation(), access.Name.Identifier.ValueText + " is outside the read-only query policy.");
        }

        if (_allowHostMutation && node is InvocationExpressionSyntax call)
        {
            RejectForeignDocumentMutation(found, seen, model, call);
        }
    }

    private static bool ReferencesOwnLocal(SemanticModel model, AnonymousFunctionExpressionSyntax lambda)
    {
        var local = BoundLocal(model, lambda);
        if (local is null)
        {
            return false;
        }

        foreach (var name in lambda.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            var symbol = model.GetSymbolInfo(name).Symbol;
            if (SymbolEqualityComparer.Default.Equals(symbol, local))
            {
                return true;
            }
        }

        return false;
    }

    private static ILocalSymbol? BoundLocal(SemanticModel model, AnonymousFunctionExpressionSyntax lambda)
    {
        if (lambda.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator })
        {
            return model.GetDeclaredSymbol(declarator) as ILocalSymbol;
        }

        if (lambda.Parent is AssignmentExpressionSyntax { Left: IdentifierNameSyntax left })
        {
            return model.GetSymbolInfo(left).Symbol as ILocalSymbol;
        }

        return null;
    }

    private static void CheckSymbol(List<CompilerDiagnostic> found, HashSet<string> seen, ISymbol? symbol, SyntaxNode node)
    {
        if (symbol is null || symbol.Kind == SymbolKind.ErrorType || IsGenerated(symbol))
        {
            return;
        }

        CheckType(found, seen, symbol, node.GetLocation());
        if (symbol is IMethodSymbol method)
        {
            CheckMember(found, seen, method, node.GetLocation());
            CheckType(found, seen, method.ReturnType, node.GetLocation());
            foreach (var parameter in method.Parameters)
            {
                CheckType(found, seen, parameter.Type, node.GetLocation());
            }
        }
        else if (symbol is IPropertySymbol property)
        {
            CheckMember(found, seen, property, node.GetLocation());
            CheckType(found, seen, property.Type, node.GetLocation());
        }
        else if (symbol is IEventSymbol)
        {
            Add(found, seen, node.GetLocation(), "event subscription is outside the read-only query policy.");
        }
    }

    private static void CheckType(List<CompilerDiagnostic> found, HashSet<string> seen, ISymbol symbol, Location location)
    {
        var space = NamespaceOf(symbol);
        if (MatchesPrefix(space, out var prefix))
        {
            Add(found, seen, location, prefix + " is outside the read-only query policy.");
        }

        if (symbol is not INamedTypeSymbol named)
        {
            return;
        }

        if (named.ContainingNamespace?.ToDisplayString() == "System" && ForbiddenBclTypes.Contains(named.Name))
        {
            Add(found, seen, location, named.Name + " is outside the read-only query policy.");
        }

        if (space.StartsWith("Autodesk.Revit", StringComparison.Ordinal) && ForbiddenRevitTypes.Contains(named.Name))
        {
            Add(found, seen, location, named.Name + " is outside the read-only query policy.");
        }

        if (named.Name == "Type" && named.ContainingNamespace?.ToDisplayString() == "System" && symbol.Kind != SymbolKind.NamedType)
        {
            Add(found, seen, location, "System.Type reflection is outside the read-only query policy.");
        }
    }

    private static void CheckMember(List<CompilerDiagnostic> found, HashSet<string> seen, ISymbol symbol, Location location)
    {
        var owner = symbol.ContainingType;
        if (owner is null)
        {
            return;
        }

        if (symbol.Name == "GetType")
        {
            Add(found, seen, location, "System.Type reflection is outside the read-only query policy.");
        }

        if (owner.ContainingNamespace?.ToDisplayString() == "System" && ForbiddenBclTypes.Contains(owner.Name))
        {
            Add(found, seen, location, owner.Name + " is outside the read-only query policy.");
        }

        var ownerSpace = NamespaceOf(owner);
        if (owner.Name == "Type" && ownerSpace == "System")
        {
            Add(found, seen, location, "System.Type reflection is outside the read-only query policy.");
        }

        if (IsDeniedEffect(symbol.Name)
            && owner.Name is "Document" or "UIDocument" or "Application" or "UIApplication")
        {
            Add(found, seen, location, symbol.Name + " is outside the read-only query policy.");
        }

        if (owner.Name is "RevitLinkType" or "RevitLinkInstance"
            && symbol.Name is "Reload" or "Unload" or "Load" or "LoadFrom")
        {
            Add(found, seen, location, symbol.Name + " is outside the read-only query policy.");
        }

        if (ForbiddenNetworkMembers.TryGetValue(owner.OriginalDefinition.ToDisplayString(), out var networkMembers)
            && networkMembers.Contains(symbol.Name))
        {
            Add(found, seen, location, owner.Name + "." + symbol.Name + " reaches a cloud service and is outside the read-only query policy.");
        }

        if (_allowHostMutation && IsLiveActiveView(symbol, owner))
        {
            Add(found, seen, location, LiveActiveViewMessage);
        }

        if (_allowHostMutation && IsLinkReferenceConstruction(symbol, owner))
        {
            Add(found, seen, location, "Reference." + symbol.Name + LinkReferenceMessageSuffix);
        }

        var declaredName = owner.OriginalDefinition.ToDisplayString();
        if (!_allowHostMutation
            && ForbiddenDeclaredMembers.TryGetValue(declaredName, out var declaredMembers)
            && declaredMembers.Contains(symbol.Name))
        {
            Add(found, seen, location, declaredName + "." + symbol.Name + " is outside the read-only query policy.");
        }

        if (ownerSpace.StartsWith("Autodesk.Revit", StringComparison.Ordinal)
            && symbol is IMethodSymbol
            && (symbol.Name.StartsWith("add_", StringComparison.Ordinal) || symbol.Name.StartsWith("remove_", StringComparison.Ordinal)))
        {
            Add(found, seen, location, "event subscription is outside the read-only query policy.");
        }
    }

    internal const string LiveActiveViewMessage =
        "Document.ActiveView is outside the generated C# write policy. Use the injected activeView variable, which is the view captured when the preview started.";

    /// <summary>
    /// ADR-0030: generated write receives the active view frozen at preview. Reading the live
    /// <c>Document.ActiveView</c> would let apply act on whichever view has focus at approval time.
    /// CAP-0020 read keeps its policy and still allows the property.
    /// </summary>
    private static bool IsLiveActiveView(ISymbol symbol, INamedTypeSymbol owner)
    {
        return symbol is IPropertySymbol { Name: "ActiveView" }
            && owner.Name == "Document"
            && owner.ContainingNamespace?.ToDisplayString() == "Autodesk.Revit.DB";
    }

    internal const string LinkReferenceMessageSuffix =
        " is outside the generated C# write policy. BIM-IT gives linkedSelection as native elements; build no link reference from them.";

    /// <summary>
    /// ADR-0033: write policy 7 denies the two Reference members that turn an element, or text, into a link reference.
    /// Revit 2026.5 terminated natively in SetReferences on a link reference paired with the wrong instance. This is not
    /// an exhaustive guard: other APIs can still yield geometry references from linked content.
    /// </summary>
    private static bool IsLinkReferenceConstruction(ISymbol symbol, INamedTypeSymbol owner)
    {
        return symbol is IMethodSymbol { Name: "CreateLinkReference" or "ParseFromStableRepresentation" }
            && owner.Name == "Reference"
            && owner.ContainingNamespace?.ToDisplayString() == "Autodesk.Revit.DB";
    }

    private static void RejectRevitPropertyWrite(
        List<CompilerDiagnostic> found,
        HashSet<string> seen,
        SemanticModel model,
        ExpressionSyntax target)
    {
        var expression = Unwrap(target);
        foreach (var symbol in PropertySymbols(model, expression))
        {
            if (!IsRevitType(symbol.ContainingType))
            {
                continue;
            }

            if (_allowHostMutation)
            {
                if (symbol.ContainingType?.Name == "Document" && !LeftmostIs(expression, "doc"))
                {
                    Add(found, seen, expression.GetLocation(), symbol.Name + " assignment is outside the generated C# write policy.");
                }

                continue;
            }

            Add(found, seen, expression.GetLocation(), symbol.Name + " assignment is outside the read-only query policy.");
        }
    }

    private static IEnumerable<IPropertySymbol> PropertySymbols(SemanticModel model, ExpressionSyntax expression)
    {
        var info = model.GetSymbolInfo(expression);
        if (info.Symbol is IPropertySymbol property)
        {
            yield return property;
        }

        foreach (var candidate in info.CandidateSymbols)
        {
            if (candidate is IPropertySymbol candidateProperty)
            {
                yield return candidateProperty;
            }
        }
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        return expression;
    }

    private static bool IsRevitType(INamedTypeSymbol? type)
    {
        var space = type?.ContainingNamespace?.ToDisplayString() ?? "";
        return space.Equals("Autodesk.Revit", StringComparison.Ordinal)
            || space.StartsWith("Autodesk.Revit.", StringComparison.Ordinal);
    }

    private static bool IsGenerated(ISymbol symbol)
    {
        return symbol.Name == CompilerProtocol.ChargeIdentifier
            || symbol.ContainingType?.Name == CompilerProtocol.GeneratedTypeName;
    }

    private static bool IsUser(Location location)
    {
        if (!location.IsInSource)
        {
            return false;
        }

        var mapped = location.GetMappedLineSpan();
        return string.Equals(mapped.Path, CompilerProtocol.QueryPath, StringComparison.Ordinal);
    }

    private static void CheckText(List<CompilerDiagnostic> found, HashSet<string> seen, string text, Location location)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 300)
        {
            return;
        }

        if (MatchesPrefix(text.Replace("global::", "", StringComparison.Ordinal), out var prefix))
        {
            Add(found, seen, location, prefix + " is outside the read-only query policy.");
        }
    }

    private static bool MatchesPrefix(string text, out string prefix)
    {
        foreach (var candidate in ForbiddenPrefixes)
        {
            if (!text.StartsWith(candidate, StringComparison.Ordinal))
            {
                continue;
            }

            if (text.Length == candidate.Length)
            {
                prefix = candidate;
                return true;
            }

            var next = text[candidate.Length];
            if (next is '.' or '+' or '<')
            {
                prefix = candidate;
                return true;
            }
        }

        prefix = "";
        return false;
    }

    private static bool IsInterop(string name)
    {
        return name.Contains("DllImport", StringComparison.Ordinal)
            || name.Contains("LibraryImport", StringComparison.Ordinal)
            || name.Contains("UnmanagedCallersOnly", StringComparison.Ordinal);
    }

    private static string NamespaceOf(ISymbol symbol)
    {
        if (symbol is INamespaceSymbol space)
        {
            return space.ToDisplayString();
        }

        return symbol.ContainingNamespace?.ToDisplayString() ?? "";
    }

    private static string SyntaxName(SyntaxNode node)
    {
        return node.Kind().ToString();
    }

    private static void RejectForeignDocumentMutation(
        List<CompilerDiagnostic> found,
        HashSet<string> seen,
        SemanticModel model,
        InvocationExpressionSyntax invocation)
    {
        var symbol = model.GetSymbolInfo(invocation).Symbol;
        var owner = symbol?.ContainingType;
        if (symbol is null || owner is null)
        {
            return;
        }

        var space = owner.ContainingNamespace?.ToDisplayString() ?? "";
        var creation = space.StartsWith("Autodesk.Revit.Creation", StringComparison.Ordinal);
        var foreignDocument = owner.Name == "Document"
            && space.StartsWith("Autodesk.Revit", StringComparison.Ordinal)
            && (symbol.Name == "Delete" || symbol.Name.StartsWith("Create", StringComparison.Ordinal));
        if (!creation && !foreignDocument)
        {
            return;
        }

        if (LeftmostIs(invocation.Expression, "doc"))
        {
            return;
        }

        Add(found, seen, invocation.GetLocation(), symbol.Name + " is outside the generated C# write policy.");
    }

    private static bool LeftmostIs(ExpressionSyntax expression, string identifier)
    {
        var current = Unwrap(expression);
        while (current is MemberAccessExpressionSyntax member)
        {
            current = Unwrap(member.Expression);
        }

        return current is IdentifierNameSyntax name && name.Identifier.ValueText == identifier;
    }

    private static bool IsDeniedEffect(string name)
    {
        if (_allowHostMutation && name == "Regenerate")
        {
            return false;
        }

        return ForbiddenEffectMembers.Contains(name);
    }

    private static void Add(List<CompilerDiagnostic> found, HashSet<string> seen, Location location, string message)
    {
        if (!IsUser(location) && !location.IsInSource)
        {
            return;
        }

        if (_allowHostMutation)
        {
            message = message.Replace(" the read-only query policy.", " the generated C# write policy.", StringComparison.Ordinal);
            if (message.Contains("Reflection", StringComparison.Ordinal)
                || message.Contains("System.Type reflection", StringComparison.Ordinal)
                || message.Contains("dynamic is outside", StringComparison.Ordinal))
            {
                message += " Use a typed API member instead of reflection.";
            }
        }

        var span = location.GetMappedLineSpan();
        var diagnostic = CompilerDiagnostic.Create(
            CompilerResultCodes.PolicyRejected,
            span.StartLinePosition.Line + 1,
            span.StartLinePosition.Character + 1,
            message);
        if (seen.Add(diagnostic.Code + ":" + diagnostic.Line + ":" + diagnostic.Column + ":" + diagnostic.Message))
        {
            found.Add(diagnostic);
        }
    }
}

internal static class CompilerDiagnosticList
{
    public static IReadOnlyList<CompilerDiagnostic> Merge(params IEnumerable<CompilerDiagnostic>[] groups)
    {
        return groups
            .SelectMany(group => group)
            .Take(CompilerProtocol.MaxDiagnostics)
            .ToImmutableArray();
    }

    public static IReadOnlyList<CompilerDiagnostic> FromCompiler(IEnumerable<Diagnostic> diagnostics)
    {
        var converted = new List<CompilerDiagnostic>();
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Severity != DiagnosticSeverity.Error)
            {
                continue;
            }

            var span = diagnostic.Location.GetMappedLineSpan();
            converted.Add(CompilerDiagnostic.Create(
                diagnostic.Id,
                diagnostic.Location.IsInSource ? span.StartLinePosition.Line + 1 : 0,
                diagnostic.Location.IsInSource ? span.StartLinePosition.Character + 1 : 0,
                diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)));
        }

        return converted;
    }
}
