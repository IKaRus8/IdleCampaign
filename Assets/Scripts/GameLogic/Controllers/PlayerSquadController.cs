using GameLogic.Interfaces;
using GameLogic.Services;
using UnityEngine;
using Zenject;

namespace GameLogic.Controllers
{
    public class PlayerSquadController : MonoBehaviour
    {
        private ISquadUnitsStateManager _squadUnitsStateManager;
        private RunSession _run;

        [Inject]
        private void Construct(ISquadUnitsStateManager squadUnitsStateManager, RunSession run)
        {
            _squadUnitsStateManager = squadUnitsStateManager;
            _run = run;
        }

        private void FixedUpdate()
        {
            if (_run.IsActive)
                _squadUnitsStateManager.RunState();
        }
    }
}
