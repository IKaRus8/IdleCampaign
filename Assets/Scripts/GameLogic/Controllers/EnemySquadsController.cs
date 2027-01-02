using GameLogic.Interfaces;
using GameLogic.Services;
using UnityEngine;
using Zenject;

public class EnemySquadsController : MonoBehaviour
{
    private ISquadEnemyStateManager _enemySquadStateManager;
    private RunSession _run;

    [Inject]
    private void Construct(ISquadEnemyStateManager squadEnemyStateManager, RunSession run)
    {
        _enemySquadStateManager = squadEnemyStateManager;
        _run = run;
    }

    private void FixedUpdate()
    {
        if (_run.IsActive)
            _enemySquadStateManager.RunState();
    }
}
