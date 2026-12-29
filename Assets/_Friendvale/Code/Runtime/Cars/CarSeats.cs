using Friendvale.People;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>
    /// People in cars: call `Hold` every frame for whoever sits in a seat, the player, a friend or an actor in a story.
    /// The driver's hands go with the steering wheel.
    /// </summary>
    public static class CarSeats
    {
        const float Rim = 0.185f;

        /// <summary>One seat of this car as it is now; 0 is the driver's.</summary>
        public static Seat Seat(this Car car, int number)
        {
            var kind = car.Kind;
            var place = kind.seats[number];
            var wheel = car.Model.Column;
            return new Seat
            {
                Place = new Vec(place.x, place.y, place.z), Back = kind.leans[number], Roof = kind.roofs[number], Drives = number == 0,
                Wheel = new Vec(wheel.x, wheel.y, wheel.z), Lean = wheel.w, Rim = Rim, Turned = car.Steer * Mathf.Deg2Rad * 9f,
                Look = number == 0 ? Mathf.Clamp(car.Steer * 0.012f, -0.35f, 0.35f) : 0f, Time = Time.time + number * 1.3f,
            };
        }

        /// <summary>Shows somebody in a seat. `inside` leads from beside the car (0) into the seat (1).</summary>
        public static void Hold(this Car car, Person person, int number, float inside = 1f) => person.SitIn(car.transform, car.Seat(number), inside);
    }
}
