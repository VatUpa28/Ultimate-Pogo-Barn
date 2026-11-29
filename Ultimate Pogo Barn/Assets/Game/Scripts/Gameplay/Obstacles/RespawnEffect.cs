using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Ultimate Pogo Barn/Effects/Respawn")]
public class RespawnEffect : ObstacleEffect {
    public override void Apply(GameObject player, Action respawn) {
        respawn();
    }
}
