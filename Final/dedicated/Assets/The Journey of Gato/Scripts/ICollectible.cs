using UnityEngine;

public enum CollectibleType
{
    Coin,
    HealthPotion,
    PowerUp,
    Shuriken
}

public interface ICollectible
{
    void Collect();
}