using System;

namespace PixelArtManager.Commands
{
    public interface IUndoableCommand
    {
        string Description { get; }
        void Execute();
        void Undo();
    }
}
