using System;
using System.Collections.Generic;
using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// The menu a click opens on something, like Scribblenauts: its picture and name with a button
    /// for each thing that can be done with it (carry, feed, ride...). The HUD draws it; a button,
    /// the X or a click anywhere else closes it.
    /// </summary>
    public static class ObjectMenu
    {
        public readonly struct Option
        {
            public readonly string Label;
            public readonly Action Run;

            public Option(string label, Action run)
            {
                Label = label;
                Run = run;
            }
        }

        static readonly List<Option> options = new List<Option>();

        /// <summary>What the menu is about (its picture), or null when closed.</summary>
        public static GameObject Subject { get; private set; }
        public static string Title { get; private set; }
        public static IReadOnlyList<Option> Options => options;
        public static bool IsOpen => Subject != null;

        /// <summary>Raised when the menu opens, changes or closes.</summary>
        public static event Action Changed;

        /// <summary>Set by the HUD: whether a screen point (Input System coordinates) is over the menu.</summary>
        public static Func<Vector2, bool> Covers;

        public static void Open(GameObject subject, string title, IEnumerable<Option> choices)
        {
            Subject = subject;
            Title = title;
            options.Clear();
            options.AddRange(choices);
            Changed?.Invoke();
        }

        public static void Close()
        {
            if (Subject == null && options.Count == 0) return;
            Subject = null;
            options.Clear();
            Changed?.Invoke();
        }

        /// <summary>Runs an option and closes the menu.</summary>
        public static void Choose(int index)
        {
            if (index < 0 || index >= options.Count) return;
            var run = options[index].Run;
            Close();
            run?.Invoke();
        }
    }
}
