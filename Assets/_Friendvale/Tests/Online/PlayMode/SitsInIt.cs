using Friendvale.People;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>
    /// Measures how far the player's body is from the car it sits in, at the end of each picture, when everybody has moved. Asked any earlier,
    /// the car is already one step ahead. In a file of its own, or Unity doesn't keep to the order below.
    /// </summary>
    [DefaultExecutionOrder(5000)]
    public sealed class SitsInIt : MonoBehaviour
    {
        public Transform Car;
        public float Most;
        public int Looks;

        void LateUpdate()
        {
            Looks++;
            Most = Mathf.Max(Most, Vector3.Distance(PlayerBody.Current.Person.transform.position, Car.position));
        }
    }
}
