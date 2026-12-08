using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    /// <summary>
    /// Audit log of every Twitch popup, letter and message: TwitchColonists.log in RimWorld's save data
    /// folder (next to Config and Saves), out of the player's way. Rolls over to .old at 1 MB.
    /// Line format: "time \t text [\t event]". The event data, on the one "received" line per sub event,
    /// lets <see cref="Dialog_TwitchEventLog"/> re-trigger it.
    /// </summary>
    public static class TwitchEventLog
    {
        private const long MaxBytes = 1024 * 1024;
        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";
        private static bool writeFailed;

        public struct Entry
        {
            public string time;
            public string text;
            public SubEvent? ev;
            public bool choice; // a reward-choice line: offers Re-prompt instead of Re-trigger
        }

        public static string FilePath => Path.Combine(GenFilePaths.SaveDataFolderPath, "TwitchColonists.log");

        /// <summary>
        /// <see cref="FilePath"/> for display: everything above the save data folder is replaced with "...",
        /// so the PC's user name (part of the full path) never shows, e.g. on stream.
        /// </summary>
        public static string DisplayPath => HidePaths(FilePath);

        /// <summary>Replaces the save data folder's full path in any text (paths, exception messages) with ".../{folder name}".</summary>
        public static string HidePaths(string text)
        {
            string folder = GenFilePaths.SaveDataFolderPath.TrimEnd('/', '\\');
            if (text.NullOrEmpty() || folder.Length == 0)
                return text;
            string shortFolder = "..." + Path.DirectorySeparatorChar + Path.GetFileName(folder);
            // Windows paths may appear with either slash.
            return text.Replace(folder, shortFolder).Replace(folder.Replace('\\', '/'), shortFolder);
        }

        /// <param name="choice">Marks a reward-choice line, so the log window offers to re-prompt it.</param>
        public static void Write(string text, SubEvent? ev = null, bool choice = false)
        {
            try
            {
                string path = FilePath;
                var file = new FileInfo(path);
                if (file.Exists && file.Length > MaxBytes)
                {
                    string old = path + ".old";
                    File.Delete(old);
                    File.Move(path, old);
                }
                string line = DateTime.Now.ToString(TimeFormat, CultureInfo.InvariantCulture) + "\t" + OneLine(text);
                if (ev is SubEvent e)
                    line += "\t" + Encode(e, choice);
                File.AppendAllText(path, line + "\n");
            }
            catch (Exception e)
            {
                // Logging must never break a reward; report once so a broken log path is noticed.
                if (!writeFailed)
                {
                    writeFailed = true;
                    Log.Warning("[Twitch Colonists] Could not write " + DisplayPath + ": " + HidePaths(e.Message));
                }
            }
        }

        /// <summary>The newest <paramref name="max"/> entries, newest first.</summary>
        public static List<Entry> ReadNewest(int max)
        {
            var entries = new List<Entry>();
            try
            {
                if (!File.Exists(FilePath))
                    return entries;
                string[] lines = File.ReadAllLines(FilePath);
                for (int i = lines.Length - 1; i >= 0 && entries.Count < max; i--)
                {
                    if (lines[i].Length == 0)
                        continue;
                    string[] parts = lines[i].Split('\t');
                    entries.Add(parts.Length < 2
                        ? new Entry { time = "", text = lines[i] }
                        : new Entry { time = parts[0], text = parts[1], ev = parts.Length > 2 ? Decode(parts[2]) : null, choice = parts.Length > 2 && IsChoice(parts[2]) });
                }
            }
            catch (Exception e)
            {
                entries.Add(new Entry { time = "", text = "Could not read " + DisplayPath + ": " + HidePaths(e.Message) });
            }
            return entries;
        }

        private static string OneLine(string text) => text.Replace("\t", " ").Replace("\r", "").Replace("\n", " ");

        // Name last, so it may contain anything but tabs and newlines.
        internal static string Encode(SubEvent ev, bool choice) =>
            "count=" + ev.count + ";bits=" + ev.bits + ";points=" + ev.points + ";anonymous=" + (ev.anonymous ? 1 : 0) +
            ";color=" + OneLine(ev.color ?? "") + (choice ? ";kind=choice" : "") + ";name=" + OneLine(ev.name ?? "");

        internal static bool IsChoice(string data) => data.Contains(";kind=choice;");

        /// <summary>Reads "key=value;...;name=..." in any order; name is last and takes the rest. "bits" is optional (older lines).</summary>
        internal static SubEvent? Decode(string data)
        {
            var values = new Dictionary<string, string>();
            int i = 0;
            while (i < data.Length)
            {
                int eq = data.IndexOf('=', i);
                if (eq < 0)
                    return null;
                string key = data.Substring(i, eq - i);
                int end = key == "name" ? data.Length : data.IndexOf(';', eq);
                if (end < 0)
                    end = data.Length;
                values[key] = data.Substring(eq + 1, end - eq - 1);
                i = end + 1;
            }
            string Get(string key) => values.TryGetValue(key, out string v) ? v : null;
            if (!int.TryParse(Get("count"), out int c) || !int.TryParse(Get("points"), out int p) ||
                Get("anonymous") == null || Get("color") == null || string.IsNullOrEmpty(Get("name")))
                return null;
            int.TryParse(Get("bits"), out int b);
            return new SubEvent { count = c, bits = b, points = p, anonymous = Get("anonymous") == "1", color = Get("color"), name = Get("name") };
        }
    }

    /// <summary>Shows the event log, newest first: Re-trigger on each received event, Re-prompt on each reward choice.</summary>
    public class Dialog_TwitchEventLog : Window
    {
        private const int MaxEntries = 500;
        private const float TimeWidth = 140f;
        private const float ButtonWidth = 100f;

        private List<TwitchEventLog.Entry> entries;
        private List<float> heights;
        private float heightsWidth = -1f;
        private Vector2 scroll;

        public Dialog_TwitchEventLog()
        {
            doCloseX = true;
            doCloseButton = true;
            closeOnClickedOutside = true;
            draggable = true;
            Reload();
        }

        public override Vector2 InitialSize => new Vector2(860f, 620f);

        private void Reload()
        {
            entries = TwitchEventLog.ReadNewest(MaxEntries);
            heightsWidth = -1f;
        }

        public override void DoWindowContents(Rect inRect)
        {
            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width - 110f, 35f), "TwitchColonists_Twitch_LogTitle".Translate());
            Text.Font = GameFont.Small;
            if (Widgets.ButtonText(new Rect(inRect.xMax - 100f, y, 100f, 30f), "TwitchColonists_Twitch_LogRefresh".Translate()))
                Reload();
            y += 38f;

            GUI.color = Color.gray;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), TwitchEventLog.DisplayPath);
            GUI.color = Color.white;
            y += 28f;

            // Leave room for the window's own close button.
            Rect outRect = new Rect(inRect.x, y, inRect.width, inRect.yMax - y - CloseButSize.y - 10f);
            if (entries.Count == 0)
            {
                Widgets.Label(outRect, "TwitchColonists_Twitch_LogEmpty".Translate());
                return;
            }

            float textWidth = outRect.width - 16f - TimeWidth - ButtonWidth - 10f;
            if (heightsWidth != textWidth)
            {
                heightsWidth = textWidth;
                heights = entries.Select(e => Mathf.Max(30f, Text.CalcHeight(e.text, textWidth) + 6f)).ToList();
            }
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, heights.Sum());

            bool canTrigger = Current.ProgramState == ProgramState.Playing && Find.AnyPlayerHomeMap != null;
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            float rowY = 0f;
            for (int i = 0; i < entries.Count; i++)
            {
                TwitchEventLog.Entry entry = entries[i];
                Rect row = new Rect(0f, rowY, viewRect.width, heights[i]);
                rowY += heights[i];
                if (row.yMax < scroll.y || row.y > scroll.y + outRect.height)
                    continue; // off screen
                if (i % 2 == 1)
                    Widgets.DrawLightHighlight(row);

                GUI.color = Color.gray;
                Widgets.Label(new Rect(row.x + 4f, row.y + 3f, TimeWidth, row.height), entry.time);
                GUI.color = Color.white;
                Widgets.Label(new Rect(row.x + TimeWidth, row.y + 3f, textWidth, row.height), entry.text);

                if (entry.ev is SubEvent ev)
                {
                    // Received lines re-run the whole event; choice lines just show the choice popup again.
                    bool choice = entry.choice;
                    Rect button = new Rect(row.xMax - ButtonWidth, row.y + 2f, ButtonWidth, 26f);
                    string buttonLabel = (choice ? "TwitchColonists_Twitch_LogReprompt" : "TwitchColonists_Twitch_LogRetrigger").Translate();
                    if (Widgets.ButtonText(button, buttonLabel, active: canTrigger) && canTrigger)
                        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                            (choice ? "TwitchColonists_Twitch_LogRepromptConfirm" : "TwitchColonists_Twitch_LogRetriggerConfirm")
                                .Translate(ev.name, TwitchRewards.Worth(ev)),
                            () =>
                            {
                                if (choice)
                                    TwitchRewards.Reprompt(ev);
                                else
                                    TwitchRewards.Handle(ev, retriggered: true);
                                Reload();
                            }));
                    if (!canTrigger)
                        TooltipHandler.TipRegion(button, "TwitchColonists_Twitch_LogRetriggerNeedsGame".Translate());
                }
            }
            Widgets.EndScrollView();
        }
    }
}