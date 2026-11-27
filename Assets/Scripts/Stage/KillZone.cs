using UnityEngine;

namespace SteamEngineer
{
    public class KillZone : MonoBehaviour
    {
        public int damage = 2;
        public Transform respawnPoint;

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.TryGetComponent(out PlayerController player)) return;
            player.TakeHit(damage, transform.position);
            if (respawnPoint != null) player.transform.position = respawnPoint.position;
            else
            {
                var spawn = GameObject.Find("PlayerSpawn");
                if (spawn != null) player.transform.position = spawn.transform.position;
            }
            if (player.TryGetComponent(out Rigidbody2D body)) body.linearVelocity = Vector2.zero;
        }
    }
}
