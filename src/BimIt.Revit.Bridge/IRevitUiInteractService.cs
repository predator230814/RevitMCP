using BimIt.Revit.Contracts;

namespace BimIt.Revit.Bridge;

/// <summary>
/// CAP-0022 transient Revit UI interaction. Changes the Revit selection or the active view's zoom. Never opens a model
/// transaction, never creates a controlled-write intent, and never mutates the document.
/// </summary>
public interface IRevitUiInteractService
{
    Task<UiInteractResult> InteractAsync(
        UiInteractRequest request,
        CancellationToken cancellationToken);
}
