using UnityEngine; // ScriptableObject ve Inspector özelliklerini kullanmamızı sağlar.

[CreateAssetMenu(menuName = "Game/EnemyData")] // Project penceresinden Game/EnemyData menüsüyle düşman verisi oluşturur.
public class EnemyData : ScriptableObject // Düşman türünün ortak ayarlarını sahne nesnelerinden ayrı saklar.
{ // Sınıfın gövdesi burada başlar.
    [Header("Can ve Hareket")] // Can ve hareket ayarlarını Inspector'da gruplar.
    [Min(1)] public int maxHealth = 50; // Düşmanın başlayacağı ve ulaşabileceği en yüksek canı belirler.
    [Min(0f)] public float patrolSpeed = 2f; // Devriye sırasında uygulanacak hızı belirler.
    [Min(0f)] public float chaseSpeed = 3.5f; // Oyuncuyu kovalarken veya kaçarken uygulanacak hızı belirler.

    [Header("Algılama ve Saldırı")] // Algılama ve saldırı ayarlarını Inspector'da gruplar.
    [Min(0f)] public float detectionRange = 7f; // Düşmanın oyuncuyu fark edebileceği en uzak mesafeyi belirler.
    [Min(0f)] public float attackRange = 1.5f; // Düşmanın saldırı yapabileceği en uzak mesafeyi belirler.
    [Min(0)] public int attackDamage = 10; // Düşmanın her saldırıda vereceği hasarı belirler.
    [Min(0.01f)] public float attackCooldown = 1f; // Düşmanın iki saldırı arasında bekleyeceği süreyi saniye olarak belirler.

    [Header("Kaçma Ayarı")] // Düşmanın düşük canla ilgili davranışını gruplar.
    [Range(0f, 1f)] public float fleeHealthPercentage = 0.3f; // Can bu maksimum can oranına inince menzilli düşmanın kaçmasını sağlar.
} // EnemyData sınıfının gövdesi burada biter.
