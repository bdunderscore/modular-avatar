#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc.Conditions;
using UnityEditor.Animations;

namespace nadena.dev.modular_avatar.core.editor.rc
{
    internal sealed class EffectConditionDnf
    {
        private readonly IReadOnlyList<Clause> _clauses;

        private EffectConditionDnf(IEnumerable<Clause> clauses)
        {
            _clauses = Normalize(clauses);
        }

        public static EffectConditionDnf False { get; } = new(Array.Empty<Clause>());
        public static EffectConditionDnf True { get; } = new(new[] { new Clause() });

        public bool IsFalse => _clauses.Count == 0;
        internal bool IsTrue => _clauses.Count == 1 && _clauses[0].Bounds.Count == 0;

        public static EffectConditionDnf FromExpression(IExpression expression, bool negate = false)
        {
            return expression switch
            {
                Constant constant => constant.Value != negate ? True : False,
                NotNode not => FromExpression(not.Inner, !negate),
                AndNode and => Combine(and.Children, negate, isAnd: !negate),
                OrNode or => Combine(or.Children, negate, isAnd: negate),
                ParameterExpression parameter => FromParameter(parameter.ParameterName, parameter.Mode,
                    parameter.Threshold, negate),
                InternalParameterCondition parameter => FromParameter(parameter.ParameterName,
                    ParameterExpression.ConditionMode.GreaterThan, 0.5f, negate),
                _ => throw new NotSupportedException($"Unlowered expression type {expression.GetType().FullName}")
            };
        }

        public EffectConditionDnf And(EffectConditionDnf other)
        {
            if (IsFalse || other.IsFalse) return False;
            if (IsTrue) return other;
            if (other.IsTrue) return this;

            var clauses = new List<Clause>();
            foreach (var left in _clauses)
            foreach (var right in other._clauses)
            {
                var clause = left.And(right);
                if (clause != null) clauses.Add(clause);
            }

            return new EffectConditionDnf(clauses);
        }

        public EffectConditionDnf Or(EffectConditionDnf other)
        {
            if (IsFalse) return other;
            if (other.IsFalse) return this;
            if (IsTrue || other.IsTrue) return True;
            return new EffectConditionDnf(_clauses.Concat(other._clauses));
        }

        public IEnumerable<ImmutableList<AnimatorCondition>> ToAnimatorClauses()
        {
            foreach (var clause in _clauses)
            {
                var conditions = ImmutableList.CreateBuilder<AnimatorCondition>();
                foreach (var (parameter, bounds) in clause.Bounds.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    if (bounds.Lower.HasValue)
                    {
                        conditions.Add(new AnimatorCondition
                        {
                            parameter = parameter,
                            mode = AnimatorConditionMode.Greater,
                            threshold = bounds.Lower.Value
                        });
                    }

                    if (bounds.Upper.HasValue)
                    {
                        conditions.Add(new AnimatorCondition
                        {
                            parameter = parameter,
                            mode = AnimatorConditionMode.Less,
                            threshold = bounds.Upper.Value
                        });
                    }
                }

                yield return conditions.ToImmutable();
            }
        }

        private static EffectConditionDnf Combine(IEnumerable<IExpression> children, bool negate, bool isAnd)
        {
            var result = isAnd ? True : False;
            foreach (var child in children)
            {
                var condition = FromExpression(child, negate);
                result = isAnd ? result.And(condition) : result.Or(condition);
            }

            return result;
        }

        private static EffectConditionDnf FromParameter(string name, ParameterExpression.ConditionMode mode, float threshold,
            bool negate)
        {
            if (float.IsNaN(threshold) ||
                mode == ParameterExpression.ConditionMode.GreaterThan && threshold == float.PositiveInfinity ||
                mode == ParameterExpression.ConditionMode.LessThan && threshold == float.NegativeInfinity)
            {
                return negate ? True : False;
            }

            if (negate)
            {
                mode = mode == ParameterExpression.ConditionMode.GreaterThan
                    ? ParameterExpression.ConditionMode.LessThan
                    : ParameterExpression.ConditionMode.GreaterThan;
                threshold = mode == ParameterExpression.ConditionMode.LessThan
                    ? threshold.NextLargest()
                    : threshold.NextSmallest();
            }

            var bounds = new Bounds();
            if (mode == ParameterExpression.ConditionMode.GreaterThan) bounds.Lower = threshold;
            else bounds.Upper = threshold;
            return new EffectConditionDnf(new[] { new Clause(name, bounds) });
        }

        private static IReadOnlyList<Clause> Normalize(IEnumerable<Clause> clauses)
        {
            var normalized = new List<Clause>();
            foreach (var clause in clauses)
            {
                if (normalized.Any(existing => existing.Subsumes(clause))) continue;
                normalized.RemoveAll(existing => clause.Subsumes(existing));
                normalized.Add(clause);
            }

            return normalized;
        }

        private sealed class Clause
        {
            public readonly Dictionary<string, Bounds> Bounds;

            public Clause()
            {
                Bounds = new Dictionary<string, Bounds>(StringComparer.Ordinal);
            }

            public Clause(string parameter, Bounds bounds) : this()
            {
                Bounds.Add(parameter, bounds);
            }

            private Clause(Dictionary<string, Bounds> bounds)
            {
                Bounds = bounds;
            }

            public Clause? And(Clause other)
            {
                var combined = new Dictionary<string, Bounds>(Bounds, StringComparer.Ordinal);
                foreach (var (parameter, bounds) in other.Bounds)
                {
                    if (combined.TryGetValue(parameter, out var existing))
                    {
                        var merged = existing.And(bounds);
                        if (!merged.IsPossible) return null;
                        combined[parameter] = merged;
                    }
                    else
                    {
                        combined.Add(parameter, bounds);
                    }
                }

                return new Clause(combined);
            }

            public bool Subsumes(Clause other)
            {
                foreach (var (parameter, bounds) in Bounds)
                {
                    if (!other.Bounds.TryGetValue(parameter, out var otherBounds) || !bounds.Subsumes(otherBounds))
                        return false;
                }

                return true;
            }
        }

        private struct Bounds
        {
            public float? Lower;
            public float? Upper;

            public readonly bool IsPossible => !Lower.HasValue || !Upper.HasValue || Lower.Value.NextLargest() < Upper.Value;

            public readonly Bounds And(Bounds other)
            {
                return new Bounds
                {
                    Lower = !Lower.HasValue ? other.Lower : !other.Lower.HasValue ? Lower : Math.Max(Lower.Value, other.Lower.Value),
                    Upper = !Upper.HasValue ? other.Upper : !other.Upper.HasValue ? Upper : Math.Min(Upper.Value, other.Upper.Value)
                };
            }

            public readonly bool Subsumes(Bounds other)
            {
                return (!Lower.HasValue || other.Lower.HasValue && Lower.Value <= other.Lower.Value) &&
                       (!Upper.HasValue || other.Upper.HasValue && Upper.Value >= other.Upper.Value);
            }
        }
    }
}
