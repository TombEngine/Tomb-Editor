#nullable enable

using System.Threading;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers
{
    public class CompilerStatistics
    {
        public int BoxCount { get; set; }
        public int OverlapCount { get; set; }
        public int ObjectTextureCount { get; set; }
        public override string ToString()
        {
            return "Boxes: " + BoxCount + " | Overlaps: " + OverlapCount + " | TexInfos: " + ObjectTextureCount;
        }
    }

    public abstract class LevelCompiler
    {
        protected readonly Level _level;
        protected readonly string _dest;
        protected readonly IProgressReporter _progressReporter;

        protected LevelCompiler(Level level, string dest, IProgressReporter progressReporter)
        {
            _level = level;
            _dest = dest;
            _progressReporter = progressReporter;
        }

        protected void ReportProgress(float percentage, string message)
        {
            _progressReporter.ReportProgress(percentage, message);
        }

        public abstract CompilerStatistics CompileLevel(CancellationToken cancelToken);
    }
}
