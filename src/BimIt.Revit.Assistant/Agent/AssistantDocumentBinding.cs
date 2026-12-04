namespace BimIt.Revit.Assistant;

/// <summary>
/// Which Revit documents the conversation's analysis results came from. The read facade records the
/// <c>document_id</c> it injected into each successful document-bound read. The UI-interaction facade sends element
/// references back only while exactly one document has been observed.
///
/// A Revit <c>UniqueId</c> is not guaranteed unique across independent documents or copies of the same project, and a
/// result does not say which earlier result its references belong to. Once reads in two different documents have
/// happened in one conversation, the Assistant cannot tell whose references the model is passing, so select and focus
/// fail closed (<see cref="IsAmbiguous"/>). This is a deliberately conservative V1 guard, not a result registry. New
/// Chat clears it.
/// </summary>
internal sealed class AssistantDocumentBinding
{
    private readonly object _gate = new();
    private readonly HashSet<string> _documents = new(StringComparer.Ordinal);

    /// <summary>The single document of this conversation's document-bound reads, or null when none or more than one.</summary>
    public string? SourceDocumentId
    {
        get
        {
            lock (_gate)
            {
                return _documents.Count == 1 ? _documents.First() : null;
            }
        }
    }

    /// <summary>True when document-bound reads in this conversation touched more than one document.</summary>
    public bool IsAmbiguous
    {
        get
        {
            lock (_gate)
            {
                return _documents.Count > 1;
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
            _documents.Add(documentId);
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _documents.Clear();
        }
    }
}
