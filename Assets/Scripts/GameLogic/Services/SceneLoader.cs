using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using Models;
using Models.Interfaces;
using UnityEngine;

namespace GameLogic.Services
{
    public sealed class SceneLoader
    {
        private readonly CharacterPrefabFactory _characters;
        private readonly Transform _playerParent;
        private readonly ISquadUnitsProvider _players;

        public SceneLoader(CharacterPrefabFactory characters, Transform playerParent, ISquadUnitsProvider players)
        {
            _characters = characters;
            _playerParent = playerParent;
            _players = players;
        }

        public async UniTask<IUnit> LoadPlayerAsync(RunSpec spec, CancellationToken token)
        {
            var definition = spec.Combat.Player;
            var player = await _characters.InstantiateAsync(definition.PrefabKey, _playerParent, token);

            var registered = false;
            try
            {
                token.ThrowIfCancellationRequested();
                var unit = new Unit(player, definition.Stats);
                registered = _players.TryAddUnit(unit);
                if (!registered)
                    throw new InvalidOperationException($"The squad refused to register {definition.PrefabKey}.");

                return unit;
            }
            finally
            {
                if (!registered)
                    UnityEngine.Object.Destroy(player);
            }
        }
    }
}
