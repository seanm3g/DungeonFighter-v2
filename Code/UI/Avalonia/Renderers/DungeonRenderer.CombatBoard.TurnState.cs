using Avalonia.Media;
using RPGGame;
using RPGGame.Actions;
using RPGGame.Combat.Sequence;
using RPGGame.Data;
using RPGGame.UI.ColorSystem;
using RPGGame.UI.Avalonia.Display;
using RPGGame.UI.Avalonia.Feedback;
using RPGGame.UI.Avalonia.Layout;
using RPGGame.UI.Avalonia.Managers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RPGGame.UI.Avalonia.Renderers
{

    public partial class DungeonRenderer
    {
        private static readonly Color BoardHazardColor = Color.FromRgb(90, 210, 160);
        private const int BoardQueueLength = 1;

        /// <summary>One resolved action as the board shows it on NOW and the timeline (a swing, or a room hazard with no swing).</summary>
        internal sealed record BoardAct(Actor Actor, Action Action, CombatSequenceSwingInfo? Swing, int QuietRoll = 0, int QuietNeed = 0)
        {
            /// <summary>A room turn that rolled under its strike threshold: shown as a QUIET card, nothing happens.</summary>
            public bool Quiet => QuietRoll > 0;

            /// <summary>A turn a stun skipped: no swing, shown as a STUNNED card.</summary>
            public bool Stunned => ReferenceEquals(Action, StunnedTurnAction);
        }

        /// <summary>The newest act, pushed once per swing / hazard turn.</summary>
        private static BoardAct? _boardNowAct;
        /// <summary>The hero on the board this frame: enemy cards preview their damage after this hero's Defense.</summary>
        private Character? _boardHero;
        private static CombatSequenceSwingInfo? _boardRegisteredSwing;
        private static long _boardSwingTurn = -1, _boardHazardTurn = -1, _boardStunTurn = -1;
        private static Enemy? _boardEnemy;

        /// <summary>The branch box OUTCOME picked for the live swing; on ACTION its card slides from there into NOW,
        /// unless NOW already holds that action (<see cref="_boardLandKeep"/>).</summary>
        private static CombatSequenceSwingInfo? _boardLandSwing;
        private static BoardRect _boardLandFrom;
        private static bool _boardLandKeep;

        /// <summary>The swing whose card is flying from its branch into NOW, and when it left.</summary>
        private static CombatSequenceSwingInfo? _boardLandStartedFor;
        private static DateTimeOffset _boardLandStartUtc;

        /// <summary>Combo action each actor was lined up on at rest; a rolling entry keeps it after ComboStep moves on.</summary>
        private static readonly Dictionary<Actor, string> _boardRestComboName = new(ReferenceEqualityComparer.Instance);

        /// <summary>The board's reading of the turn in progress, built once per paint.</summary>
        internal sealed class BoardTurnView
        {
            public CombatSequenceSwingInfo? LiveSwing;
            public int Stage = 7;
            public double P = 1.0, Raw = 1.0;
            public BoardAct? HazardAct;
            public List<CombatTurnQueueEntry> Queue = new();

            /// <summary>The acting entity's turn counts as spent in <see cref="Queue"/>, and the length it is pushed out by.</summary>
            public bool Spent;
            public double ActingLength = 1.0;

            /// <summary>The acting entity while its turn hasn't fired: its combo step is held where it stood before the turn.</summary>
            public Actor? HoldActor;

            /// <summary>The acting turn has come down from the timeline into NOW (after its callout), and how far its card
            /// has flown (1 once it sits on NOW).</summary>
            public bool TurnInNow;
            public double DownT = 1.0;

            /// <summary>When the acting turn's card settled on NOW (the end of its fly-down).</summary>
            public DateTimeOffset DownLandedUtc;

            /// <summary>Who holds NOW, the act its turn has pushed (null before the swing registers), and the action it
            /// is lined up on (null for the room).</summary>
            public Actor? NowActor;
            public TimelineAct? NowTurnAct;
            public Action? NowProjected;

            /// <summary>An act still playing out after its turn ended (shown on NOW until it completes).</summary>
            public BoardAct? LingeringAct;

            /// <summary>ACTION has fired, so the queue moves on to whoever acts after this turn.</summary>
            public bool Triggered => LiveSwing != null ? Stage >= 3 : HazardAct != null;
        }

        private static void PushBoardAct(BoardAct act)
        {
            RecordTimelineAct(act);
            _boardNowAct = act;
        }

        private static BoardTurnView BuildBoardTurnView(Character player, Enemy enemy)
        {
            var v = new BoardTurnView();
            var last = CombatSequenceHudState.ActiveSwing;
            bool finished = CombatSequenceHudState.IsFinished;
            if (!ReferenceEquals(_boardEnemy, enemy))
            {
                // New fight: drop the last fight's cards and don't replay its final swing.
                _boardEnemy = enemy;
                _boardNowAct = null;
                _boardRegisteredSwing = last;
                ResetBoardTimeline();
            }

            v.LiveSwing = LiveSwingFor(player) ?? LiveSwingFor(enemy) ?? (last?.Source is Environment r ? LiveSwingFor(r) : null);
            if (v.LiveSwing != null)
                (v.Stage, v.P, v.Raw) = LiveStage();

            long turn = CombatTurnQueue.TurnSerial;
            var acting = CombatTurnQueue.ActingEntity;
            var swing = v.LiveSwing ?? (finished ? last : null);
            if (swing != null && !ReferenceEquals(swing, _boardRegisteredSwing))
            {
                _boardRegisteredSwing = swing;
                if (ReferenceEquals(swing.Source, acting))
                    _boardSwingTurn = turn;
                // A room roll that comes up short lands on NOW as a QUIET card.
                PushBoardAct(swing.Source is Environment && swing.Outcome == CombatSequenceSwingOutcome.Miss
                    ? new BoardAct(swing.Source, swing.Action, swing, swing.Roll, swing.Thresholds?.MinHit ?? 0)
                    : new BoardAct(swing.Source, swing.Action, swing));
            }

            // A room turn lands on NOW whether it strikes or rolls quiet, so a miss still takes its place in the sequence.
            // When the room's roll plays as a sequence (the die tumbles like a swing) the swing above registers it;
            // this places it directly only when no sequence plays (instant log).
            if (v.LiveSwing == null && acting is Environment room && _boardSwingTurn != turn)
            {
                var hazard = CombatTurnQueue.ActingAction;
                bool rollPlays = CombatSequencePresenter.ShouldPlay() || CombatSequenceFlavorPresenter.ShouldPlay();
                if ((hazard != null && !rollPlays) || CombatTurnQueue.ActingQuiet)
                {
                    if (_boardHazardTurn != turn)
                    {
                        _boardHazardTurn = turn;
                        PushBoardAct(hazard != null
                            ? new BoardAct(room, hazard, null)
                            : new BoardAct(room, CombatSequenceBuilder.QuietRoomAction, null, room.LastStrikeRoll, room.LastStrikeRollThreshold));
                    }
                    v.HazardAct = _boardNowAct;
                }
            }

            // A turn that began stunned skips its swing: it lands on NOW as a STUNNED card (and on the timeline after it).
            if (v.LiveSwing == null && acting is Character stunnedActor && CombatTurnQueue.ActingStunned && _boardSwingTurn != turn)
            {
                if (_boardStunTurn != turn)
                {
                    _boardStunTurn = turn;
                    PushBoardAct(new BoardAct(stunnedActor, StunnedTurnAction, null));
                }
                v.HazardAct = _boardNowAct;
            }

            // Turn handlers advance the actor's timeline only after the swing displays, so once ACTION fires
            // (or the swing has finished inside the same turn) the queue projects the actor past this turn.
            bool spent = acting != null && (v.Triggered || (v.LiveSwing == null && _boardSwingTurn == turn));
            double length = (v.LiveSwing?.Action ?? v.HazardAct?.Action ?? _boardNowAct?.Action)?.Length ?? 1.0;
            v.Spent = spent;
            v.ActingLength = length;
            // Once the swing has fired, a free combo action it earned is the next roll; likewise a room trigger it rolled
            // joins the queue only once its die has shown the face.
            v.Queue = CombatTurnQueue.GetUpcoming(BoardQueueLength, spent, length, showFreeAction: spent, showPendingTrigger: spent);
            UpdateBoardTimeline(v, player, enemy);
            return v;
        }

        private static Color BoardActorColor(Actor actor) => actor switch
        {
            Environment => BoardHazardColor,
            Enemy => AsciiArtAssets.Colors.Red,
            _ => AsciiArtAssets.Colors.Gold
        };
    }
}
