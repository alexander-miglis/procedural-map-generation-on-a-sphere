using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>The people of a town by what they are and what they are doing.</summary>
/// <remarks>
/// Metres, the ground at y = 0 and facing +Z like every other figure, but for these:
///
/// Sit: under the hips the seat is at y = 0.45 and the soles are on the ground, so they are put down where the
/// bench stands and not on it. Lie, and those who fell on their back: the feet are towards +Z and the head
/// towards -Z, so somebody asleep by a fire that they face has their feet to it.
/// Shoot: the arrow goes to +Z from about 1.4 m up, 0.8 m ahead; it leaves the string at pose 5.
/// Hammer: the blow falls at pose 0, on something about 0.87 m high and 0.78 m ahead.
/// Fight: the other one is meant to be 1.4 to 1.8 m ahead; the blow lands at pose 4.
/// Fall: pose 7 is how they stay lying, which is what Dead is made of. Run it from 0 to 7/8 of a round and stop.
/// </remarks>
public static class Townsfolk
{
    /// <summary>How many different ones there are of each role. Any look is taken modulo this.</summary>
    public const int Looks = 6;

    /// <summary>
    /// The eight poses of whatever they are doing, the same corners in the same order in each, so that a shader
    /// can go from one to the next.
    /// </summary>
    /// <param name="age">Of a child, years: how tall it is and what it wears go by that.</param>
    public static KitMesh[] Build(Role role, bool woman, int look, RealmColours colours, Doing doing, int lod, int age = 0)
    {
        Dress dress = Dress.Of(role, woman, look, colours, age).For(doing);
        var poses = new KitMesh[Creatures.PosesPerCycle];
        for (int i = 0; i < poses.Length; i++)
        {
            // The dead do not stir.
            if (doing == Doing.Dead && i > 0)
            {
                poses[i] = poses[0];
                continue;
            }
            var m = new MoverMesh(role.ToString());
            Folk.Draw(m, dress, Doings.Of(dress, doing, i), lod);
            m.Mesh.Footprint = doing is Doing.Lie or Doing.Dead or Doing.Fall ? new Vector2(0.5f, 0.9f) : new Vector2(0.3f, 0.3f);
            poses[i] = m.Mesh;
        }
        return poses;
    }

    /// <summary>How tall a child of that age is, metres.</summary>
    public static float Tall(int age) => (float)Stature.Height(age);

    /// <summary>What <see cref="Figure.Moved"/> has to grow by for one round of the poses: metres for a gait, seconds otherwise.</summary>
    public static double Round(Role role, bool woman, Doing doing, int age = 0) => doing switch
    {
        Doing.Walk or Doing.Run or Doing.March or Doing.Carry or Doing.Ring or Doing.Hoop or Doing.Gallop or Doing.Fetch or Doing.Gather or Doing.Drive => Dress.Stride(role, woman, doing, age),
        Doing.Stand => role == Role.Child ? 3.5 : 7,
        Doing.Guard => 9,
        Doing.Sit or Doing.SitGround => 7,
        Doing.Lie => 5,
        Doing.Kneel => 7,
        Doing.Talk => 3.4,
        Doing.Beg => 4.5,
        Doing.Hammer => 1.2,
        Doing.Sweep => 1.9,
        Doing.Drink => 5.5,
        Doing.Cheer => 0.9,
        Doing.Fight => 1.1,
        Doing.Shoot => 3.6,
        Doing.Shove => 1.4,
        Doing.Cower => 1.0,
        Doing.Fall => 1.0,
        // These two are what Core's Game counts in: a kick every other second, and a blow for a blow.
        Doing.Kick => 2,
        Doing.Fence => 1.24,
        Doing.Boast => 0.9,
        Doing.Crouch => 3.1,
        Doing.Doll => 4.2,
        Doing.Learn => 9,
        Doing.Recite => 3.6,
        Doing.Sing => 5,
        Doing.Herd => 6,
        _ => 2
    };
}
