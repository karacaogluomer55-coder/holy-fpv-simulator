namespace HolyFpv.Core.Builder;

/// <summary>
/// Bounded deep-cloning Undo/Redo history stack for Stadium Track Builder edits.
/// </summary>
public sealed class TrackUndoStack
{
    public const int DefaultMaxDepth = 50;

    private readonly int _maxDepth;
    private readonly LinkedList<CustomTrackDefinition> _undoStack = new();
    private readonly LinkedList<CustomTrackDefinition> _redoStack = new();

    public TrackUndoStack(int maxDepth = DefaultMaxDepth)
    {
        if (maxDepth < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDepth), "Max depth must be at least 1.");
        }

        _maxDepth = maxDepth;
    }

    public bool CanUndo => _undoStack.Count > 0;

    public bool CanRedo => _redoStack.Count > 0;

    public int UndoCount => _undoStack.Count;

    public int RedoCount => _redoStack.Count;

    public void PushSnapshot(CustomTrackDefinition state)
    {
        ArgumentNullException.ThrowIfNull(state);

        PushBounded(_undoStack, state.DeepClone());
        _redoStack.Clear();
    }

    public CustomTrackDefinition? Undo(CustomTrackDefinition current)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (_undoStack.Count == 0)
        {
            return null;
        }

        CustomTrackDefinition previous = _undoStack.Last!.Value;
        _undoStack.RemoveLast();

        PushBounded(_redoStack, current.DeepClone());
        return previous.DeepClone();
    }

    public CustomTrackDefinition? Redo(CustomTrackDefinition current)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (_redoStack.Count == 0)
        {
            return null;
        }

        CustomTrackDefinition next = _redoStack.Last!.Value;
        _redoStack.RemoveLast();

        PushBounded(_undoStack, current.DeepClone());
        return next.DeepClone();
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }

    private void PushBounded(LinkedList<CustomTrackDefinition> target, CustomTrackDefinition snapshot)
    {
        target.AddLast(snapshot);
        while (target.Count > _maxDepth)
        {
            target.RemoveFirst();
        }
    }
}
