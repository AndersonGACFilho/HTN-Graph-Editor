namespace SpikeBench
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Control experiment: a line-for-line C# port of htnspike.cpp (interned int keys, slot array,
    /// undo log, reusable buffers, no records/events/validation). Separates "C++ vs C#" from
    /// "lean spike algorithm vs full-featured core".
    /// </summary>
    public sealed class ManagedSpike
    {
        private struct Slot
        {
            public bool Present;
            public HtnValue Value;
        }

        private struct Cond
        {
            public int Key;
            public int Op;
            public HtnValue Expected;
        }

        private struct Eff
        {
            public int Key;
            public HtnValue Operand;
        }

        private sealed class Task
        {
            public bool IsPrimitive;
            public string Id;
            public Cond[] Conditions = Array.Empty<Cond>();
            public Eff[] Effects = Array.Empty<Eff>();
            public int[] Methods = Array.Empty<int>();
        }

        private sealed class Method
        {
            public Cond[] Conditions = Array.Empty<Cond>();
            public Func<Slot[], bool> Check;
            public int[] Subtasks = Array.Empty<int>();
        }

        private readonly List<Task> _tasks = new List<Task>();
        private readonly List<Method> _methods = new List<Method>();
        private readonly Dictionary<string, int> _keys = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _taskIds = new Dictionary<string, int>(StringComparer.Ordinal);
        private Slot[] _initial;
        private Slot[] _work;
        private (int Key, Slot Previous)[] _log = new (int, Slot)[64];
        private int _logCount;
        private int[] _plan = new int[64];
        private int _planCount;
        private int[] _feasible = new int[64];
        private int _feasibleCount;
        private int _root;

        /// <summary>0: data; 1: acquire_key precondition is a lambda; 2: every method precondition is.</summary>
        public ManagedSpike(int mode)
        {
            foreach (var k in new[] { "has_key", "at_key", "at_door", "door_open", "done" })
            {
                _keys[k] = _keys.Count;
            }

            void Prim(string id, (string, bool)[] pre, (string, bool)[] eff)
            {
                var t = new Task { IsPrimitive = true, Id = id };
                t.Conditions = Array.ConvertAll(pre, p => new Cond { Key = _keys[p.Item1], Op = 0, Expected = HtnValue.Bool(p.Item2) });
                t.Effects = Array.ConvertAll(eff, e => new Eff { Key = _keys[e.Item1], Operand = HtnValue.Bool(e.Item2) });
                _taskIds[id] = _tasks.Count;
                _tasks.Add(t);
            }

            Prim("go_to_key", new[] { ("has_key", false) }, new[] { ("at_key", true), ("at_door", false) });
            Prim("pickup_key", new[] { ("at_key", true), ("has_key", false) }, new[] { ("has_key", true) });
            Prim("go_to_door", new[] { ("has_key", true), ("door_open", false) }, new[] { ("at_door", true), ("at_key", false) });
            Prim("open_door", new[] { ("at_door", true), ("has_key", true), ("door_open", false) }, new[] { ("door_open", true) });
            Prim("go_to_goal", new[] { ("door_open", true), ("done", false) }, new[] { ("done", true), ("at_door", false) });
            foreach (var c in new[] { "escape", "ensure_has_key", "ensure_door_open" })
            {
                _taskIds[c] = _tasks.Count;
                _tasks.Add(new Task { Id = c });
            }

            void M(string compound, string id, (string, bool)[] pre, params string[] subs)
            {
                var m = new Method { Subtasks = Array.ConvertAll(subs, s => _taskIds[s]) };
                if (mode == 2 || (mode == 1 && id == "ensure_has_key.acquire_key"))
                {
                    var keys = Array.ConvertAll(pre, p => _keys[p.Item1]);
                    var expected = Array.ConvertAll(pre, p => p.Item2 ? 1L : 0L);
                    m.Check = slots =>
                    {
                        for (var i = 0; i < keys.Length; i++)
                        {
                            var s = slots[keys[i]];
                            if (!s.Present || s.Value.Kind != 0 || s.Value.I != expected[i])
                            {
                                return false;
                            }
                        }

                        return true;
                    };
                }
                else
                {
                    m.Conditions = Array.ConvertAll(pre, p => new Cond { Key = _keys[p.Item1], Op = 0, Expected = HtnValue.Bool(p.Item2) });
                }

                var owner = _tasks[_taskIds[compound]];
                var methods = new int[owner.Methods.Length + 1];
                owner.Methods.CopyTo(methods, 0);
                methods[methods.Length - 1] = _methods.Count;
                owner.Methods = methods;
                _methods.Add(m);
            }

            M("escape", "escape.exit_through_open_door", new[] { ("done", false), ("door_open", true) }, "go_to_goal");
            M("escape", "escape.prepare_and_exit", new[] { ("done", false), ("door_open", false) }, "ensure_has_key", "ensure_door_open", "go_to_goal");
            M("ensure_has_key", "ensure_has_key.already_has_key", new[] { ("has_key", true) });
            M("ensure_has_key", "ensure_has_key.acquire_key", new[] { ("has_key", false) }, "go_to_key", "pickup_key");
            M("ensure_door_open", "ensure_door_open.already_open", new[] { ("door_open", true) });
            M("ensure_door_open", "ensure_door_open.open_door", new[] { ("door_open", false), ("has_key", true) }, "go_to_door", "open_door");
            _root = _taskIds["escape"];
            _initial = new Slot[_keys.Count];
            for (var i = 0; i < _initial.Length; i++)
            {
                _initial[i] = new Slot { Present = true, Value = HtnValue.Bool(false) };
            }

            _work = new Slot[_keys.Count];
        }

        public string TaskId(int task) => _tasks[task].Id;

        public int[] Output => _plan;

        /// <summary>Plans the root from the initial state; returns the task count.</summary>
        public int Plan()
        {
            Array.Copy(_initial, _work, _initial.Length);
            _logCount = 0;
            _planCount = 0;
            _feasibleCount = 0;
            if (!PlanTask(_root, 0))
            {
                throw new InvalidOperationException("no plan");
            }

            return _planCount;
        }

        private static bool Satisfied(Slot[] slots, Cond[] conditions)
        {
            for (var i = 0; i < conditions.Length; i++)
            {
                var c = conditions[i];
                var s = slots[c.Key];
                if (!s.Present)
                {
                    return false;
                }

                bool equal;
                if (s.Value.Kind == 0 || c.Expected.Kind == 0)
                {
                    equal = s.Value.Kind == c.Expected.Kind && s.Value.I == c.Expected.I;
                }
                else if (s.Value.Kind == 1 && c.Expected.Kind == 1)
                {
                    equal = s.Value.I == c.Expected.I;
                }
                else
                {
                    // Simplified (not exact) Int/Float equality; ordering operators are not ported: unused by this fixture.
                    equal = (s.Value.Kind == 1 ? s.Value.I : s.Value.F) == (c.Expected.Kind == 1 ? c.Expected.I : c.Expected.F);
                }

                switch (c.Op)
                {
                    case 0:
                        if (!equal)
                        {
                            return false;
                        }

                        break;
                    case 1:
                        if (equal)
                        {
                            return false;
                        }

                        break;
                    default:
                        throw new NotSupportedException("ordering operators are not ported in the control experiment");
                }
            }

            return true;
        }

        private void Write(int key, HtnValue value)
        {
            if (_logCount == _log.Length)
            {
                Array.Resize(ref _log, _log.Length * 2);
            }

            _log[_logCount++] = (key, _work[key]);
            _work[key] = new Slot { Present = true, Value = value };
        }

        private bool PlanTask(int taskId, int depth)
        {
            var task = _tasks[taskId];
            if (task.IsPrimitive)
            {
                if (!Satisfied(_work, task.Conditions))
                {
                    return false;
                }

                foreach (var e in task.Effects)
                {
                    Write(e.Key, e.Operand);
                }

                _plan[_planCount++] = taskId;
                return true;
            }

            if (depth >= 64)
            {
                return false;
            }

            var frame = _feasibleCount;
            foreach (var m in task.Methods)
            {
                var method = _methods[m];
                if (Satisfied(_work, method.Conditions) && (method.Check == null || method.Check(_work)))
                {
                    _feasible[_feasibleCount++] = m;
                }
            }

            var frameEnd = _feasibleCount;
            for (var k = frame; k < frameEnd; k++)
            {
                var method = _methods[_feasible[k]];
                var checkpoint = _logCount;
                var planStart = _planCount;
                var ok = true;
                foreach (var sub in method.Subtasks)
                {
                    if (!PlanTask(sub, depth + 1))
                    {
                        ok = false;
                        break;
                    }
                }

                if (ok)
                {
                    _feasibleCount = frame;
                    return true;
                }

                while (_logCount > checkpoint)
                {
                    var entry = _log[--_logCount];
                    _work[entry.Key] = entry.Previous;
                }

                _planCount = planStart;
            }

            _feasibleCount = frame;
            return false;
        }
    }
}
