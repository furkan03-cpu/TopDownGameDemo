using System; // C# event'leri için Action türünü kullanmamızı sağlar.
using UnityEngine; // MonoBehaviour, SerializeField, Mathf ve Debug gibi Unity araçlarını sağlar.

public class HealthSystem : MonoBehaviour, IDamageable, IHealable // Bu bileşen hasar ve iyileşme arayüzlerini uygular.
{ // Sınıfın gövdesi burada başlar.
    [SerializeField, Min(1)] private int maxHealth = 100; // Maksimum can değerini Inspector'dan ayarlanabilir yapar ve en az 1 olmasını önerir.

    public int CurrentHealth { get; private set; } // Güncel canı dışarıya okunabilir, yalnızca bu sınıfa yazılabilir olarak sunar.
    public event Action<int, int> OnHealthChanged; // Can değiştiğinde önceki ve yeni can değerleriyle dinleyicileri bilgilendirir.
    public event Action OnDied; // Can sıfıra ulaştığında dinleyicileri ölüm hakkında bilgilendirir.

    private void Awake() // Bileşen hazırlanırken canı maksimum değerine ayarlar.
    { // Awake metodunun gövdesi burada başlar.
        CurrentHealth = maxHealth; // Nesne oyuna başladığında tam canla başlamasını sağlar.
    } // Awake metodunun gövdesi burada biter.

    public void TakeDamage(int amount) // IDamageable arayüzünün istediği hasar metodunu uygular.
    { // TakeDamage metodunun gövdesi burada başlar.
        if (amount <= 0 || CurrentHealth <= 0) return; // Geçersiz hasarı ve zaten ölmüş nesneye gelen hasarı yok sayar.

        int previousHealth = CurrentHealth; // Canı değiştirmeden önceki değeri event için saklar.
        CurrentHealth = Mathf.Max(0, CurrentHealth - amount); // Hasarı uygular ve canın sıfırın altına düşmesini engeller.
        Debug.Log($"{name} hasar aldı. Kalan can: {CurrentHealth}/{maxHealth}.", this); // Hasar sonrası kalan canı Console'a yazar.
        OnHealthChanged?.Invoke(previousHealth, CurrentHealth); // Dinleyicilere eski ve yeni can değerlerini bildirir.

        if (CurrentHealth == 0) OnDied?.Invoke(); // Can ilk kez sıfıra indiğinde ölüm event'ini tetikler.
    } // TakeDamage metodunun gövdesi burada biter.

    public void Heal(int amount) // IHealable arayüzünün istediği iyileştirme metodunu uygular.
    { // Heal metodunun gövdesi burada başlar.
        if (amount <= 0) return; // Sıfır veya negatif iyileştirme miktarlarının uygulanmasını engeller.

        int previousHealth = CurrentHealth; // Canı değiştirmeden önceki değeri event için saklar.
        CurrentHealth = (int)Math.Min(maxHealth, (long)CurrentHealth + amount); // Canı artırır, tam sayı taşmasını önler ve maksimum canı aşmasına izin vermez.
        Debug.Log($"{name} iyileşti. Güncel can: {CurrentHealth}/{maxHealth}.", this); // İyileşme sonrası güncel canı Console'a yazar.

        if (CurrentHealth != previousHealth) OnHealthChanged?.Invoke(previousHealth, CurrentHealth); // Can gerçekten değiştiyse dinleyicilere yeni değerleri bildirir.
    } // Heal metodunun gövdesi burada biter.
} // HealthSystem sınıfının gövdesi burada biter.
