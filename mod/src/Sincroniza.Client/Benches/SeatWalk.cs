using System.Collections;
using UnityEngine;

namespace Sincroniza.Client.Benches;

// Walks the knight to a seat with the game's own walk animation, so it never sits on top of another player.
public static class SeatWalk
{
    private const float Speed = 4f;
    private const float MaxSeconds = 3f;

    public static IEnumerator To(HeroController hero, float targetX)
    {
        hero.RelinquishControl();
        hero.StopAnimationControl();
        Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
        body.velocity = Vector2.zero;
        float direction = Mathf.Sign(targetX - hero.transform.position.x);
        if (direction > 0) hero.FaceRight(); else hero.FaceLeft();
        hero.GetComponent<tk2dSpriteAnimator>().Play("Walk");

        for (float walked = 0f; walked < MaxSeconds; walked += Time.deltaTime)
        {
            Vector3 position = hero.transform.position;
            float step = Speed * Time.deltaTime;
            if (Mathf.Abs(targetX - position.x) <= step) break;
            hero.transform.position = new Vector3(position.x + direction * step, position.y, position.z);
            yield return null;
        }

        Vector3 final = hero.transform.position;
        hero.transform.position = new Vector3(targetX, final.y, final.z);
    }
}
