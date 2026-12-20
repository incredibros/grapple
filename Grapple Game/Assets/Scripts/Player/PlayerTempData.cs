using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public struct PlayerTempData
{
    // This script contains all the info for variables that everyone uses
    // Basically the PlayerEvents but varaibles instead of actions

    public Vector2? LastCheckpoint;
    // Every checkpoint reached in this level, in the order you reached them (for the pause menu's Checkpoints list)
    public List<Vector2> VisitedCheckpoints;
    public float GameTimer;
    public int TotalDeaths;

    public int Crystals;

    public bool IsDead;
    public bool OnGround;
    public bool IsJumping;
    public bool IsFalling;
    public bool IsHanging;
    public bool IsPulling;
    public bool2 OnWall;
}
