using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using Models;
using UnityEngine;

namespace GameLogic.Services
{
    public sealed class SceneLoader : IAsyncInitialization, IDisposable
    {
        private const string PlayerKey = "DogPBR";

        private readonly CharacterPrefabFactory _characters;
        private readonly Transform _playerParent;
        private readonly ISquadUnitsProvider _players;
        private readonly CancellationTokenSource _sceneEnd = new();
        private readonly CancellationToken _sceneToken;

        public AsyncLazy Initialization { get; }

        public SceneLoader(CharacterPrefabFactory characters, Transform playerParent, ISquadUnitsProvider players)
        {
            _characters = characters;
            _playerParent = playerParent;
            _players = players;
            _sceneToken = _sceneEnd.Token;
            Initialization = UniTask.Lazy(LoadPlayerAsync);
        }

        private async UniTask LoadPlayerAsync()
        {
            var player = await _characters.InstantiateAsync(PlayerKey, _playerParent, _sceneToken);

            var registered = false;
            try
            {
                _sceneToken.ThrowIfCancellationRequested();
                registered = _players.TryAddUnit(new Unit(player));
                if (!registered)
                    throw new InvalidOperationException($"The squad refused to register {PlayerKey}.");
            }
            finally
            {
                if (!registered)
                    UnityEngine.Object.Destroy(player);
            }
        }

        public void Dispose()
        {
            if (_sceneToken.IsCancellationRequested)
                return;

            _sceneEnd.Cancel();
            _sceneEnd.Dispose();
        }
    }
}
