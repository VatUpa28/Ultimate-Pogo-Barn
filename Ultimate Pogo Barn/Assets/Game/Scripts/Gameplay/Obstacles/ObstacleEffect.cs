using System;
using UnityEngine;

public abstract class ObstacleEffect : ScriptableObject {
    public abstract void Apply(GameObject player, Action respawn);
}
