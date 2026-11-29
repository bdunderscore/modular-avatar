#nullable enable

using System.Collections.Immutable;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.ndmf.animator;

namespace nadena.dev.modular_avatar.core.editor.rc
{
    internal static class EffectBranchRouting
    {
        internal readonly struct Route
        {
            public readonly EffectConditionDnf Entry;
            public readonly EffectConditionDnf Exit;

            public Route(EffectConditionDnf entry, EffectConditionDnf exit)
            {
                Entry = entry;
                Exit = exit;
            }
        }

        internal static (Route?[] Branches, EffectConditionDnf Active) Build(EffectGroup group)
        {
            var branches = new Route?[group.Nodes.Count];
            var higherActive = EffectConditionDnf.False;

            for (var index = group.Nodes.Count - 1; index >= 0; index--)
            {
                var expression = group.Nodes[index].Expression;
                var active = EffectConditionDnf.FromExpression(expression);
                if (active.IsFalse) continue;

                var inactive = EffectConditionDnf.FromExpression(expression, negate: true);
                // Root Entry picks the first matching transition; there is no need to
                // distribute the negations of higher-priority predicates across its clauses.
                branches[index] = new Route(active, inactive.Or(higherActive));
                higherActive = higherActive.Or(active);
                if (active.IsTrue) break;
            }

            return (branches, higherActive);
        }

        internal static void AddEntryTransitions(VirtualStateMachine machine, VirtualState destination,
            EffectConditionDnf entry)
        {
            foreach (var conditions in entry.ToAnimatorClauses())
            {
                var transition = VirtualTransition.Create();
                transition.SetDestination(destination);
                transition.Conditions = conditions;
                machine.EntryTransitions = machine.EntryTransitions.Add(transition);
            }
        }

        internal static void AddExitTransitions(VirtualState state, EffectConditionDnf exit)
        {
            foreach (var conditions in exit.ToAnimatorClauses())
            {
                var transition = VirtualStateTransition.Create();
                transition.SetExitDestination();
                transition.Conditions = conditions;
                transition.ExitTime = null;
                transition.Duration = 0;
                transition.HasFixedDuration = true;
                state.Transitions = state.Transitions.Add(transition);
            }
        }
    }
}
