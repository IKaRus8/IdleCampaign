using UnityEngine;

namespace GameInfoModels
{
    public sealed class UnitOptions : MonoBehaviour
    {
        [SerializeField] private Rigidbody _rigidbody;

        public Rigidbody SquadRigidbody => _rigidbody;
    }
}