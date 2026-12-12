// Only a picture of the shuriken. Every computer flies its own copy.
// It never decides a hit: the server flies its own invisible copy in Match.cs and says who was hit.
using UnityEngine;

public class ShurikenFx : MonoBehaviour
{
    [SerializeField] private float spin = 900f;

    private float _dir;
    private CatPlayer _thrower;
    private float _dieAt;

    public void Launch(float dir, CatPlayer thrower)
    {
        _dir = dir;
        _thrower = thrower;
        _dieAt = Time.time + Match.ShurikenRange / Match.ShurikenSpeed;
    }

    private void Update()
    {
        transform.position += new Vector3(_dir * Match.ShurikenSpeed * Time.deltaTime, 0f, 0f);
        transform.Rotate(0f, 0f, -spin * _dir * Time.deltaTime);

        bool touchesCat = false;
        foreach (CatPlayer c in CatPlayer.All)
            if (c != _thrower && !c.Stunned.Value && Vector2.Distance(c.Center, transform.position) < Match.HitRadius) touchesCat = true;

        if (touchesCat || Time.time >= _dieAt) Destroy(gameObject);
    }
}
