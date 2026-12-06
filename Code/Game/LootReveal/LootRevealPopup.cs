using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.UI;

namespace RPGGame.LootReveal
{
    /// <summary>
    /// The end-of-dungeon loot reveal as a timed popup (windowed game). Each item plays its steps on a clock: a beat
    /// of anticipation (Rare and up), the drop callout, its parts one by one (slot, material, tier, how it compares,
    /// its action, modifier and rule), a "forging" build, then the item itself and its verdict. Higher rarities hold
    /// every step longer. Nothing waits on input while it plays: a click or a key (<see cref="Skip"/>) jumps to the
    /// next step. Once the last item has played the popup holds on it with a CONTINUE button
    /// (<see cref="AwaitingContinue"/>); <see cref="Continue"/> ends the session (every item stays in the bag),
    /// closes the popup and runs <c>onFinished</c>.
    /// MCP / headless play keeps the Continue-driven <see cref="LootRevealSession"/>.
    /// </summary>
    public sealed class LootRevealPopup
    {
        public enum Phase { Open, Anticipation, Drop, Part, Build, Reveal, Verdict, Hold, Close }

        public readonly record struct StepInfo(int Item, Phase Phase, int Part);

        /// <summary>One item's content for the popup.</summary>
        public sealed class ItemPlan
        {
            public ItemPlan(LootRevealEntry entry)
            {
                Entry = entry;
                Rank = LootRevealBuilder.RarityRank(entry.Item.Rarity);
                Parts = BuildParts(entry, Rank);
            }

            public LootRevealEntry Entry { get; }
            public Item Item => Entry.Item;
            public int Rank { get; }
            public string Rarity => string.IsNullOrWhiteSpace(Item.Rarity) ? "Common" : Item.Rarity.Trim();
            public string DropLine => Rank switch
            {
                0 => "A COMMON DROPS",
                1 => "AN UNCOMMON DROPS!",
                2 => "A RARE DROPS!",
                3 => "AN EPIC DROPS!",
                4 => "A LEGENDARY DROPS!",
                _ => "A MYTHIC DROPS!!"
            };
            /// <summary>The pieces named before the build: slot, material, tier, then the builder's comparison and card lines.</summary>
            public List<string> Parts { get; }
            public string VerdictLine => Entry.VerdictLine;
            public LootVerdict Verdict => Entry.Verdict;
        }

        /// <summary>Step lengths (ms) by rarity rank 0..5: the rarer, the longer every beat.</summary>
        public static int AnticipationMs(int rank) => 420 + 60 * rank;
        public static int AnticipationBeats(int rank) => rank >= 2 ? rank - 1 : 0;
        public static int DropMs(int rank) => rank == 0 ? 380 : 520 + 120 * rank;
        public static int PartMs(int rank) => rank == 0 ? 200 : 340 + 60 * rank;
        public static int BuildMs(int rank) => rank == 0 ? 320 : 600 + 380 * rank;
        public static int RevealMs(int rank) => rank == 0 ? 320 : 560 + 140 * rank;
        public static int VerdictMs(int rank) => rank == 0 ? 280 : 480;
        public static int HoldMs(int rank) => rank == 0 ? 650 : 800 + 280 * rank;
        public const int OpenMs = 180;
        public const int CloseMs = 220;

        public static LootRevealPopup? Current { get; private set; }

        /// <summary>Switch: false keeps the old Continue-driven reveal in the log.</summary>
        public static bool Enabled { get; set; } = true;

        private readonly System.Action? _onFinished;
        private bool _finished;
        private int _lastStep = -1;

        public LootRevealPopup(LootRevealSession session, System.Action? onFinished, Func<DateTimeOffset>? clock = null)
        {
            Session = session;
            _onFinished = onFinished;
            Items = session.Entries.Select(e => new ItemPlan(e)).ToList();
            var lengths = new List<int>();
            Steps = new List<StepInfo>();
            void Add(int item, Phase phase, int part, int ms)
            {
                Steps.Add(new StepInfo(item, phase, part));
                lengths.Add(ms);
            }
            Add(0, Phase.Open, 0, OpenMs);
            for (int i = 0; i < Items.Count; i++)
            {
                var plan = Items[i];
                int r = plan.Rank;
                for (int a = 0; a < AnticipationBeats(r); a++)
                    Add(i, Phase.Anticipation, a, AnticipationMs(r));
                Add(i, Phase.Drop, 0, DropMs(r));
                for (int p = 0; p < plan.Parts.Count; p++)
                    Add(i, Phase.Part, p, PartMs(r));
                Add(i, Phase.Build, 0, BuildMs(r));
                Add(i, Phase.Reveal, 0, RevealMs(r));
                Add(i, Phase.Verdict, 0, VerdictMs(r));
                Add(i, Phase.Hold, 0, HoldMs(r));
            }
            Clock = new TimedReveal(lengths, clock);
        }

        public LootRevealSession Session { get; }
        public List<ItemPlan> Items { get; }
        public List<StepInfo> Steps { get; }
        public TimedReveal Clock { get; }

        /// <summary>The step playing now (the last step once done).</summary>
        public StepInfo CurrentStep => Steps[Math.Min(Clock.Step, Steps.Count - 1)];

        public bool IsDone => Clock.IsDone;

        /// <summary>Every item has played: the popup holds on the last one until <see cref="Continue"/>.</summary>
        public bool AwaitingContinue => Clock.IsDone && !_finished;

        /// <summary>Starts the popup for <paramref name="session"/> (null when it is off or there is nothing to reveal).</summary>
        public static LootRevealPopup? Start(LootRevealSession session, System.Action? onFinished)
        {
            if (!Enabled || session == null || session.Entries.Count == 0)
                return null;
            Current = new LootRevealPopup(session, onFinished);
            return Current;
        }

        public static void Clear() => Current = null;

        /// <summary>A click or key on the popup: the current step ends now (nothing once it waits on Continue).</summary>
        public static void Skip()
        {
            if (Current is not { } popup || popup.AwaitingContinue)
                return;
            popup.Clock.Skip();
            popup.Tick();
        }

        /// <summary>
        /// The CONTINUE button: ends the session (each item stays in the bag), closes the popup and runs
        /// <c>onFinished</c> once. Pressed early, it skips whatever is left of the reveal.
        /// </summary>
        public void Continue()
        {
            if (_finished)
                return;
            Clock.Finish();
            _finished = true;
            while (Session.Current != null)
                Session.Choose(LootChoice.Keep);
            if (ReferenceEquals(Current, this))
                Current = null;
            _onFinished?.Invoke();
        }

        /// <summary>Called every frame: plays the drop cue as an item's callout starts.</summary>
        public void Tick()
        {
            int step = Clock.Step;
            if (step != _lastStep && step < Steps.Count)
            {
                _lastStep = step;
                var info = Steps[step];
                if (info.Phase == Phase.Drop && Items[info.Item].Rank >= 1)
                    TryCue(RPGGame.Audio.AudioCue.Loot_ItemPickup);
            }
        }

        private static void TryCue(RPGGame.Audio.AudioCue cue)
        {
            try { RPGGame.Audio.AudioCues.Trigger(cue); } catch { /* audio is optional */ }
        }

        private static List<string> BuildParts(LootRevealEntry entry, int rank)
        {
            var item = entry.Item;
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(entry.Slot))
                parts.Add($"Slot: {entry.Slot}");
            if (!string.IsNullOrWhiteSpace(item.Material))
                parts.Add($"Material: {item.Material}");
            if (item.Tier > 0)
                parts.Add($"Tier: {item.Tier}");
            // The builder's beats: [..."], drop, name, compare, sets, actions, modifiers, rule, verdict. Keep the middle.
            int nameIndex = rank >= 2 ? 2 : 1;
            for (int i = nameIndex + 1; i < entry.Beats.Count - 1; i++)
                parts.Add(entry.Beats[i]);
            return parts;
        }
    }
}
