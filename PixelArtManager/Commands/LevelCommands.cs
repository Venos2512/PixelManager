using System;
using System.Collections.ObjectModel;
using PixelArtManager.Models;

namespace PixelArtManager.Commands
{
    public class AddLevelCommand : IUndoableCommand
    {
        private readonly ObservableCollection<Level> _levels;
        private readonly Level _level;
        private readonly int _index;

        public string Description => $"Add Level {_level.LevelNumber}";

        public AddLevelCommand(ObservableCollection<Level> levels, Level level, int index = -1)
        {
            _levels = levels;
            _level = level;
            _index = index == -1 ? levels.Count : index;
        }

        public void Execute()
        {
            if (_index >= _levels.Count)
                _levels.Add(_level);
            else
                _levels.Insert(_index, _level);
        }

        public void Undo()
        {
            _levels.Remove(_level);
        }
    }

    public class RemoveLevelCommand : IUndoableCommand
    {
        private readonly ObservableCollection<Level> _levels;
        private readonly Level _level;
        private int _index;

        public string Description => $"Remove Level {_level.LevelNumber}";

        public RemoveLevelCommand(ObservableCollection<Level> levels, Level level)
        {
            _levels = levels;
            _level = level;
            _index = _levels.IndexOf(level);
        }

        public void Execute()
        {
            _index = _levels.IndexOf(_level);
            _levels.Remove(_level);
        }

        public void Undo()
        {
            if (_index >= 0 && _index <= _levels.Count)
                _levels.Insert(_index, _level);
            else
                _levels.Add(_level);
        }
    }

    public class ChangeLevelCommand : IUndoableCommand
    {
        private readonly Level _level;
        private readonly Level _oldState;
        private readonly Level _newState;

        public string Description => $"Change Level {_level.LevelNumber}";

        public ChangeLevelCommand(Level level, Level oldState, Level newState)
        {
            _level = level;
            _oldState = oldState.Clone();
            _newState = newState.Clone();
        }

        public void Execute()
        {
            ApplyState(_newState);
        }

        public void Undo()
        {
            ApplyState(_oldState);
        }

        private void ApplyState(Level state)
        {
            _level.Difficulty = state.Difficulty;
            _level.Colors = state.Colors;
            _level.Size = state.Size;
            _level.ImagePath = state.ImagePath;
            _level.AssignedImagePath = state.AssignedImagePath;
            _level.Status = state.Status;
            _level.ThumbnailData = state.ThumbnailData;
        }
    }

    public class AssignImageCommand : IUndoableCommand
    {
        private readonly Level _level;
        private readonly string? _oldImagePath;
        private readonly string? _newImagePath;
        private readonly byte[]? _oldThumbnail;
        private readonly byte[]? _newThumbnail;

        public string Description => $"Assign Image to Level {_level.LevelNumber}";

        public AssignImageCommand(Level level, string? newImagePath, byte[]? newThumbnail = null)
        {
            _level = level;
            _oldImagePath = level.AssignedImagePath;
            _newImagePath = newImagePath;
            _oldThumbnail = level.ThumbnailData;
            _newThumbnail = newThumbnail;
        }

        public void Execute()
        {
            _level.AssignedImagePath = _newImagePath;
            _level.ThumbnailData = _newThumbnail;
        }

        public void Undo()
        {
            _level.AssignedImagePath = _oldImagePath;
            _level.ThumbnailData = _oldThumbnail;
        }
    }
}
