using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameLogic.Interfaces
{
    public interface IRoadRunEntry
    {
        UniTask PrepareAsync(RunSpec spec, CancellationToken token);
        bool TryActivate(Guid attemptId);
    }
}
