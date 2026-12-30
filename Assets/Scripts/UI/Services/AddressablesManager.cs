using System;
using System.Runtime.ExceptionServices;
using Core.Initialization.Interfaces;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.AsyncOperations;

public class AddressablesManager : IInitializableAsync
{
    private ExceptionDispatchInfo _initializationFailure;

    public async UniTask InitializeAsync()
    {
        // Addressables can report success from a retained locator after initialization failed.
        _initializationFailure?.Throw();

        AsyncOperationHandle<IResourceLocator> handle = default;
        try
        {
            handle = Addressables.InitializeAsync(autoReleaseHandle: false);
            await handle.ToUniTask();
        }
        catch (Exception exception)
        {
            _initializationFailure = ExceptionDispatchInfo.Capture(exception);
            throw;
        }
        finally
        {
            if (handle.IsValid())
                Addressables.Release(handle);
        }
    }
}
