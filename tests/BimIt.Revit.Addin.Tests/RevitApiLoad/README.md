# RevitApiLoadStub.dll

Loadable stand-in for `RevitAPI` used by Addin and Compiler execution tests. The Nice3point `RevitAPI` package is a reference assembly and cannot be loaded for execution. This stub is not a Revit installation and implements no Revit behavior.

Identity: `RevitAPI, Version=26.4.10.0, Culture=neutral, PublicKeyToken=null`, target `net8.0`.

Types (all empty, public, default constructor):

```csharp
namespace Autodesk.Revit.DB
{
    public class Document { }

    public class Element { }

    public class ElementId { }

    public class View : Element { }

    public class RevitLinkInstance : Element { }
}
```

`View : Element` was added for ADR-0030 so the generated-write entry point `(Document, Func<Element, string>, IReadOnlyList<Element>, View, Action)` resolves in tests. Tests create instances with `RuntimeHelpers.GetUninitializedObject`; generated code under test must not call Revit members.



`RevitLinkInstance : Element` was added for ADR-0032 so the read policy 6 entry point `(Document, Func<Element, string>, Func<RevitLinkInstance, Element, string>, Action)` resolves in tests.

To rebuild: a `net8.0` class library with `AssemblyName=RevitAPI`, `AssemblyVersion=FileVersion=InformationalVersion=26.4.10.0`, `Company=Product=RevitAPI`, the description above, and the source above. Copy the output over `RevitApiLoadStub.dll`.
