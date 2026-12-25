using UnityEngine;
using ValleyRail.Core;
namespace ValleyRail
{
    [CreateAssetMenu(menuName = "Tiny Trains/Game Balance")]
    public sealed class GameBalance : ScriptableObject
    {
        public Balance values = new Balance();
    }
}
