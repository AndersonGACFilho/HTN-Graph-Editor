namespace SpikeBench
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using HtnGraph.Planning;

    public static unsafe class Program
    {
        private static readonly string[] Labels = { "data", "callback-one", "callback-all" };
        private static readonly string[] Expected = { "go_to_key", "pickup_key", "go_to_door", "open_door", "go_to_goal" };

        public static int Main(string[] args)
        {
            var iterations = args.Length > 0 ? int.Parse(args[0]) : 200_000;
            Console.WriteLine($".NET {Environment.Version}, {RuntimeInfo()}, iterations={iterations}, best of 5 after >=1.5 s warm-up");
            var ok = true;
            var csPlans = new List<string>[3];

            for (var mode = 0; mode < 3; mode++)
            {
                var (domain, roots, state) = CoreDomain.Build(mode);
                var planner = new Planner(domain, new DepthFirstStrategy(), new PlannerOptions());
                var plan = planner.Plan(roots, state).Tasks.Select(t => t.Id).ToList();
                csPlans[mode] = plan;
                ok &= plan.SequenceEqual(Expected);
                Console.WriteLine($"[C# core {Labels[mode]}] plan={string.Join(",", plan)}");
                var (ns, bytes) = Measure(iterations, () => planner.Plan(roots, state).Tasks.Count);
                Console.WriteLine($"[C# core {Labels[mode]}] ns/plan={ns:F1} bytes/plan={bytes:F1}");
            }

            for (var mode = 0; mode < 3; mode++)
            {
                var spike = new ManagedSpike(mode);
                var count = spike.Plan();
                var plan = spike.Output.Take(count).Select(spike.TaskId).ToList();
                var equal = plan.SequenceEqual(csPlans[mode]);
                ok &= equal;
                Console.WriteLine($"[C# spike port {Labels[mode]}] plan={string.Join(",", plan)} equalsCSharp={equal}");
                var (ns, bytes) = Measure(iterations, spike.Plan);
                Console.WriteLine($"[C# spike port {Labels[mode]}] ns/plan={ns:F1} bytes/plan={bytes:F1}");
            }

            for (var mode = 0; mode < 3; mode++)
            {
                using var native = new NativeDomain(mode);
                var count = native.Plan();
                var plan = native.Output.Take(count).Select(id => native.TaskNames[id]).ToList();
                var equal = plan.SequenceEqual(csPlans[mode]);
                ok &= equal;
                Console.WriteLine($"[P/Invoke {Labels[mode]}] plan={string.Join(",", plan)} equalsCSharp={equal}");
                var names = new string[64];
                var callsBefore = native.CallbackCalls;
                var (ns, bytes) = Measure(iterations, () =>
                {
                    var n = native.Plan();
                    var output = native.Output;
                    for (var i = 0; i < n; i++)
                    {
                        names[i] = native.TaskNames[output[i]];
                    }

                    return n;
                });
                var plans = native.CallbackCalls - callsBefore;
                Console.WriteLine($"[P/Invoke {Labels[mode]}] ns/plan={ns:F1} managedBytes/plan={bytes:F1} totalCallbacks={plans}");
            }

            using (var native = new NativeDomain(1))
            {
                long callsBefore = native.CallbackCalls;
                var countPlans = 1000;
                for (var i = 0; i < countPlans; i++)
                {
                    native.Plan();
                }

                Console.WriteLine($"[P/Invoke callback-one] callbacks/plan={(native.CallbackCalls - callsBefore) / (double)countPlans:F2}");
            }

            using (var native = new NativeDomain(2))
            {
                long callsBefore = native.CallbackCalls;
                var countPlans = 1000;
                for (var i = 0; i < countPlans; i++)
                {
                    native.Plan();
                }

                Console.WriteLine($"[P/Invoke callback-all] callbacks/plan={(native.CallbackCalls - callsBefore) / (double)countPlans:F2}");
            }

            using (var native = new NativeDomain(2))
            {
                var state = native.StateHandle;
                var check = Marshal.AllocCheck();
                var n = iterations * 10;
                var (baseline, _) = Measure(n, () => 1);
                Console.WriteLine($"[micro] harness baseline (delegate call, no interop) ns={baseline:F2}");
                var (noop, _) = Measure(n, () => Native.htn_noop(1));
                Console.WriteLine($"[micro] empty P/Invoke round trip ns={noop:F2}");
                var (fwdRev, _) = Measure(n, () => Native.htn_call_check(&Callbacks.Empty, state, IntPtr.Zero, 1));
                Console.WriteLine($"[micro] P/Invoke + one empty reverse callback ns={fwdRev:F2}");
                const int Inner = 1000;
                var (rev, _) = Measure(n / Inner, () => Native.htn_call_check(&Callbacks.Empty, state, IntPtr.Zero, Inner));
                Console.WriteLine($"[micro] empty reverse callback (native->managed->native) ns={rev / Inner:F2}");
                var (revQuery, _) = Measure(n / Inner, () => Native.htn_call_check(&Callbacks.CheckBools, state, check, Inner));
                Console.WriteLine($"[micro] reverse callback doing 2 htn_state_get_bool P/Invokes ns={revQuery / Inner:F2}");
                Marshal.FreeCheck(check);
            }

            Console.WriteLine(ok ? "PLAN EQUALITY: all plans equal the C# core and the fixture" : "PLAN EQUALITY: MISMATCH");
            return ok ? 0 : 1;
        }

        private static string RuntimeInfo()
        {
            return System.Runtime.InteropServices.RuntimeInformation.OSDescription + " " + System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (double NsPerOp, double BytesPerOp) Measure(int iterations, Func<int> op)
        {
            var sink = 0;
            var warm = Stopwatch.StartNew();
            while (warm.ElapsedMilliseconds < 1500)
            {
                for (var i = 0; i < 1000; i++)
                {
                    sink += op();
                }
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            var best = double.MaxValue;
            var bytesTotal = 0L;
            for (var rep = 0; rep < 5; rep++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                var sw = Stopwatch.StartNew();
                for (var i = 0; i < iterations; i++)
                {
                    sink += op();
                }

                sw.Stop();
                bytesTotal += GC.GetAllocatedBytesForCurrentThread() - before;
                best = Math.Min(best, sw.Elapsed.TotalMilliseconds * 1e6 / iterations);
            }

            if (sink == 42)
            {
                Console.Write("");
            }

            return (best, bytesTotal / (5.0 * iterations));
        }

        private static class Marshal
        {
            public static IntPtr AllocCheck()
            {
                var c = (BoolCheck*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(BoolCheck));
                c->Count = 2;
                c->Keys[0] = 0;
                c->Keys[1] = 1;
                c->Expected[0] = 0;
                c->Expected[1] = 0;
                return (IntPtr)c;
            }

            public static void FreeCheck(IntPtr c)
            {
                System.Runtime.InteropServices.NativeMemory.Free((void*)c);
            }
        }
    }
}
