using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace HoleWindows
{
    // Link production sources to synchronise cancellation and file changes precisely.
    // The CLI regression suite uses the separately compiled production executable.
    internal static class WorkerChecks
    {
        static void Expect(bool value, string phase)
        {
            if (!value) throw new InvalidOperationException("Check failed: " + phase);
        }
        static int Main(string[] args)
        {
            string root = args[0], pdb = Files.Example;
            string phase = args[1];
            var settings = Parameters.Parse(new []{null,null,phase == "running" ? "0.01" : null,"5","1993",null});
            if (phase == "running" || phase == "postprocessing")
            {
                BatchRunner runner = null;
                runner = new BatchRunner(a => { if (a.Info.status == phase) runner.Stop(); });
                var jobs = new [] {new Attempt(pdb,settings,null),new Attempt(pdb,settings,null)};
                runner.Run(root, jobs);
                Expect(jobs.All(j=>j.Info.status == "cancelled") && jobs[0].Info.pid.HasValue && !jobs[1].Info.pid.HasValue, "cancellation");
                Expect(File.Exists(jobs[0].PathOf("hole_out.txt")) && !File.Exists(jobs[0].PathOf("profile.png")), "artefacts");
                Expect(!Process.GetProcessesByName("hole").Any(q=>q.Id == jobs[0].Info.pid), "process exit");
                if (phase == "running") Expect(jobs[0].Info.exit_code != 0, "child was already done");
            }
            else
            {
                string file = Path.Combine(root,"synthetic-" + phase + ".pdb");
                File.Copy(pdb,file);
                var job = new Attempt(file, settings, null);
                var batch = new BatchRunner(a =>
                {
                    if (a.Info.status == "queued")
                        File.WriteAllText(phase == "source" ? file : job.PathOf("input.pdb"), "REMARK synthetic change");
                });
                batch.Run(root, new [] {job});
                if (phase == "source")
                    Expect(job.Info.status == "succeeded" && job.Info.input_sha256 == Files.Hash(pdb)
                        && Files.Hash(file) != job.Info.input_sha256, "source isolation");
                else Expect(job.Info.status == "failed" && job.Info.pid == null, "snapshot change");
            }
            return 0;
        }
    }
}
