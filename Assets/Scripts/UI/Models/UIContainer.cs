using UnityEngine;

public class UIContainer : MonoBehaviour
{
    [field: SerializeField]
    public Transform PlayerParent { get; private set; }

    [field: SerializeField]
    public Transform EnemiesParent { get; private set; }
}
