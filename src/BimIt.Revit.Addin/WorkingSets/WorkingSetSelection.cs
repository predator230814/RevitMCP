using BimIt.Revit.Addin.UiInteraction;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.WorkingSets;

internal static class WorkingSetSelection
{
    // Called inside the dispatched interaction. Read copies both lists under the lock without renewal.
    public static ValidatedUiInteractRequest Admit(WorkingSetRegistry registry, SelectWorkingSetRequest request)
    {
        if (request.ExtensionData is { Count: > 0 })
        {
            throw new BridgeException(CapabilityErrorCodes.InvalidUiInteraction, "Unexpected selection argument.");
        }

        var snapshot = registry.Read(request.SessionToken, request.DocumentId, request.SetId);
        if (!snapshot.Found)
        {
            var message = snapshot.Code switch
            {
                WorkingSetCodes.Expired => WorkingSetCodes.ExpiredMessage,
                WorkingSetCodes.DocumentMismatch => WorkingSetCodes.DocumentMismatchMessage,
                _ => WorkingSetCodes.NotFoundMessage
            };
            throw new BridgeException(snapshot.Code, message);
        }

        return UiInteractRequestValidator.Validate(new UiInteractRequest
        {
            Action = UiInteractActions.Select,
            DocumentId = request.DocumentId,
            ElementRefs = snapshot.HostMembers,
            LinkedElementRefs = snapshot.LinkedMembers
        });
    }
}
