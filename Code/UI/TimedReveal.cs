using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame.UI
{
    /// <summary>
    /// Clock for a popup that plays itself in timed steps (the damage breakdown, the loot reveal). Each step has a
    /// length in ms; the popup shows every step up to <see cref="Step"/> and animates the current one by
    /// <see cref="StepProgress"/>. Nothing waits on input: a click calls <see cref="Skip"/>, which jumps the clock to
    /// the end of the current step so the popup moves on sooner.
    /// </summary>
    public sealed class TimedReveal
    {
        private readonly int[] _stepMs;
        private readonly int[] _endMs;
        private readonly Func<DateTimeOffset> _now;
        private readonly DateTimeOffset _start;
        private double _skippedMs;

        public TimedReveal(IEnumerable<int> stepMs, Func<DateTimeOffset>? clock = null)
        {
            _stepMs = (stepMs ?? Array.Empty<int>()).Select(ms => Math.Max(0, ms)).ToArray();
            _endMs = new int[_stepMs.Length];
            int sum = 0;
            for (int i = 0; i < _stepMs.Length; i++)
            {
                sum += _stepMs[i];
                _endMs[i] = sum;
            }
            _now = clock ?? (() => DateTimeOffset.UtcNow);
            _start = _now();
        }

        public int StepCount => _stepMs.Length;
        public int TotalMs => _endMs.Length > 0 ? _endMs[^1] : 0;

        /// <summary>Time into the reveal, skips included.</summary>
        public double ElapsedMs => (_now() - _start).TotalMilliseconds + _skippedMs;

        /// <summary>The step playing now; <see cref="StepCount"/> once the reveal is over.</summary>
        public int Step
        {
            get
            {
                double t = ElapsedMs;
                for (int i = 0; i < _endMs.Length; i++)
                    if (t < _endMs[i])
                        return i;
                return _endMs.Length;
            }
        }

        /// <summary>0..1 through the current step (1 once done).</summary>
        public double StepProgress
        {
            get
            {
                int step = Step;
                if (step >= _stepMs.Length)
                    return 1.0;
                if (_stepMs[step] <= 0)
                    return 1.0;
                double begin = _endMs[step] - _stepMs[step];
                return Math.Clamp((ElapsedMs - begin) / _stepMs[step], 0.0, 1.0);
            }
        }

        /// <summary>0..1 through step <paramref name="index"/>: 0 before it starts, 1 once it has played.</summary>
        public double ProgressOf(int index)
        {
            int step = Step;
            if (index < step)
                return 1.0;
            return index == step ? StepProgress : 0.0;
        }

        public bool IsDone => Step >= _stepMs.Length;

        /// <summary>Jumps to the end of the current step (a click: "go faster").</summary>
        public void Skip()
        {
            int step = Step;
            if (step >= _endMs.Length)
                return;
            double gap = _endMs[step] - ElapsedMs;
            if (gap > 0)
                _skippedMs += gap;
        }

        /// <summary>Jumps to the end of the whole reveal.</summary>
        public void Finish()
        {
            double gap = TotalMs - ElapsedMs;
            if (gap > 0)
                _skippedMs += gap;
        }
    }
}
