using System;
using System.Collections.Generic;

namespace Game.Animations
{
    public sealed class AnimationRules
    {
        private readonly struct Rule
        {
            public readonly Func<string> State;
            public readonly float Fade;
            public readonly Func<bool> When;

            public Rule(Func<string> state, float fade, Func<bool> when)
            {
                State = state;
                Fade = fade;
                When = when;
            }
        }

        private readonly List<Rule> _rules = new();
        private readonly Action<string, float> _play;

        public AnimationRules(Action<string, float> play) => _play = play;

        public AnimationRules CrossFade(string state, float fade, Func<bool> when)
        {
            _rules.Add(new Rule(() => state, fade, when));
            return this;
        }

        public AnimationRules CrossFade(Func<string> state, float fade, Func<bool> when)
        {
            _rules.Add(new Rule(state, fade, when));
            return this;
        }

        public AnimationRules Hold(Func<bool> when)
        {
            _rules.Add(new Rule(null, 0f, when));
            return this;
        }

        public void Tick()
        {
            foreach (Rule rule in _rules)
            {
                if (rule.When != null && !rule.When()) continue;
                string state = rule.State?.Invoke();
                if (!string.IsNullOrEmpty(state)) _play(state, rule.Fade);
                return;
            }
        }
    }
}
