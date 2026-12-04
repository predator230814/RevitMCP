namespace BimIt.Revit.Assistant;

/// <summary>
/// The Revit document that the conversation's analysis results came from. The read facade records the
/// <c>document_id</c> it injected into each successful document-bound read. The UI-interaction facade sends element
/// references back with that recorded document, never with whatever document happens to be active, so a reference is
/// never silently rebound to another document: the add-in compares it with the active document and refuses a mismatch.
/// New Chat clears it.
/// </summary>
internal sealed class AssistantDocumentBinding
{
    private readonly object _gate = new();
    private string? _sourceDocumentId;

    /// <summary>The document of the most recent successful document-bound read in this conversation, or null.</summary>
    public string? SourceDocumentId
    {
        get
        {
            lock (_gate)
            {
                return _sourceDocumentId;
            }
        }
    }

    public void Observe(string? documentId)
    {
        if (string.IsNullOrEmpty(documentId))
        {
            return;
        }

        lock (_gate)
        {
            _sourceDocumentId = documentId;
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _sourceDocumentId = null;
        }
    }
}
