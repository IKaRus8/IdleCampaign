using GameLogic.Interfaces;
using GameLogic.Services;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using Unity.AI.Navigation;
using UnityEngine;
using Zenject;

namespace GameLogic.Controllers
{
    public class SegmentContainer : MonoBehaviour, ISegmentContainer
    {
        private const float SegmentLength = 100;

        [SerializeField]
        private List<RoadController> _roads;
        public ReactiveProperty<IRoadController> ActiveRoadRx { get; } = new();
        public ReactiveProperty<float> EdgeSegmentPos { get; } = new();

        private RunSession _run;
        private NavMeshSurface _navMeshSurface;

        private IRoadController _edgeSegment;

        [Inject]
        private void Construct(RunSession run) => _run = run;

        private void Awake()
        {
            _navMeshSurface = GetComponent<NavMeshSurface>();
        }
        private void Update()
        {
            if (!_run.IsActive)
                return;

            var currentSegment = _roads.FirstOrDefault(r => r.IsActive);

            if (currentSegment != null && !ReferenceEquals(currentSegment, ActiveRoadRx.Value))
            {
                ReplaceSegment();

                _edgeSegment = ActiveRoadRx.Value;

                ActiveRoadRx.Value = currentSegment;
            }
        }

        private void ReplaceSegment()
        {
            if (_edgeSegment != null)
            {
                var wayPoint = _edgeSegment.WayPoint + _roads.Count * SegmentLength;
                _edgeSegment.SetPosition(new Vector3(0, 0, wayPoint));
                _navMeshSurface.BuildNavMesh();

                // Subscribers can spawn an agent immediately on the moved segment.
                EdgeSegmentPos.Value = wayPoint;
            }
        }
    }
}