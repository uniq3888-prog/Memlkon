using System;
using System.Collections.Generic;

namespace MimesisClone.UI
{
    public class ScreenManager
    {
        private readonly Dictionary<string, IScreen> _screens = new Dictionary<string, IScreen>();
        private IScreen _current;

        public void AddScreen(IScreen screen)
        {
            if (screen == null)
                throw new ArgumentNullException(nameof(screen));

            _screens[screen.Id] = screen;
            screen.Hide();
        }

        public void Show(string id)
        {
            if (!_screens.TryGetValue(id, out var screen))
                throw new ArgumentException("Unknown screen id: " + id, nameof(id));

            _current?.Hide();
            _current = screen;
            _current.Show();
        }

        public bool HasScreen(string id)
        {
            return _screens.ContainsKey(id);
        }

        public void HideCurrent()
        {
            _current?.Hide();
            _current = null;
        }
    }
}
