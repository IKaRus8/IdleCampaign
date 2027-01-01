using Cysharp.Threading.Tasks;

namespace GameLogic.Interfaces
{
    public interface IAsyncInitialization
    {
        AsyncLazy Initialization { get; }
    }
}
