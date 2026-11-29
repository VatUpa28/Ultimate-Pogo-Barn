using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Ultimate Pogo Barn/Effects/Bounce")]
public class BounceEffect : ObstacleEffect {
    [SerializeField] private float jumpSpeed = 10f;

    public override void Apply(GameObject player, Action respawn) {
        Rigidbody body = player.GetComponent<Rigidbody>();
        Vector3 speed = body.linearVelocity;
        speed.y = jumpSpeed;
        body.linearVelocity = speed;
    }
}
