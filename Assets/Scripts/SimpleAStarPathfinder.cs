using System.Collections.Generic; // A* arama listeleri ve düğüm tabloları için koleksiyon türlerini sağlar.
using UnityEngine; // Vector2, Physics2D ve Inspector ayarlarını kullanmamızı sağlar.

public class SimpleAStarPathfinder : MonoBehaviour // Physics2D collider'larını kullanarak sanal grid üzerinde A* yolu bulur.
{ // Sınıfın gövdesi burada başlar.
    [Header("Sanal Grid Ayarları")] // Grid boyutu ve koordinat başlangıcını Inspector'da gruplar.
    [SerializeField, Min(0.05f)] private float cellSize = 0.5f; // Her sanal grid hücresinin dünya birimi cinsinden boyutunu belirler.
    [SerializeField] private Vector2 gridOrigin = Vector2.zero; // Grid koordinatlarının dünya üzerindeki başlangıç noktasını belirler.
    [SerializeField, Min(0.01f)] private float obstacleCheckRadius = 0.2f; // Hücre merkezinde duvar ararken kullanılacak daire yarıçapını belirler.
    [SerializeField] private LayerMask obstacleLayer; // Yalnızca duvar gibi engel katmanlarını sorguya dahil eder.
    [SerializeField, Min(1)] private int searchMarginCells = 20; // Başlangıç ve hedef çevresinde aranacak ek hücre sayısını belirler.
    [SerializeField, Min(1)] private int maxSearchIterations = 10000; // Çok geniş aramalarda tek çağrının inceleyeceği azami düğüm sayısını sınırlar.

    private static readonly Vector2Int[] Neighbors = // Her grid hücresinden incelenecek sekiz yönlü komşuları tutar.
    { // Komşu yönlerinin listesi burada başlar.
        new Vector2Int(1, 0), // Sağ komşu hücreye ilerler.
        new Vector2Int(-1, 0), // Sol komşu hücreye ilerler.
        new Vector2Int(0, 1), // Yukarı komşu hücreye ilerler.
        new Vector2Int(0, -1), // Aşağı komşu hücreye ilerler.
        new Vector2Int(1, 1), // Sağ üst çapraz komşuya ilerler.
        new Vector2Int(1, -1), // Sağ alt çapraz komşuya ilerler.
        new Vector2Int(-1, 1), // Sol üst çapraz komşuya ilerler.
        new Vector2Int(-1, -1) // Sol alt çapraz komşuya ilerler.
    }; // Komşu yönlerinin listesi burada biter.

    public List<Vector2> FindPath(Vector2 startWorld, Vector2 targetWorld) // Dünya koordinatları arasında engelleri dolaşan bir yol hesaplar.
    { // FindPath metodunun gövdesi burada başlar.
        List<Vector2> path = new List<Vector2>(); // Yol bulunamazsa boş dönecek listeyi oluşturur.
        if (cellSize <= 0f) return path; // Hatalı hücre boyutu varsa bölme hatasını önleyip boş yol döndürür.

        Vector2Int startCell = WorldToCell(startWorld); // Başlangıç konumunu grid koordinatına çevirir.
        Vector2Int targetCell = WorldToCell(targetWorld); // Hedef konumunu grid koordinatına çevirir.
        if (startCell == targetCell) return path; // Başlangıç ve hedef aynı hücredeyse yürünecek ek hücre olmadığını bildirir.

        Vector2Int minBounds = new Vector2Int(Mathf.Min(startCell.x, targetCell.x) - searchMarginCells, Mathf.Min(startCell.y, targetCell.y) - searchMarginCells); // Arama alanının sol-alt sınırını hesaplar.
        Vector2Int maxBounds = new Vector2Int(Mathf.Max(startCell.x, targetCell.x) + searchMarginCells, Mathf.Max(startCell.y, targetCell.y) + searchMarginCells); // Arama alanının sağ-üst sınırını hesaplar.
        if (IsBlocked(startCell) || IsBlocked(targetCell)) return path; // Başlangıç veya hedef duvar içindeyse geçerli yol olmadığını bildirir.

        List<Vector2Int> openSet = new List<Vector2Int> { startCell }; // İncelenmeyi bekleyen grid düğümlerini saklar.
        HashSet<Vector2Int> closedSet = new HashSet<Vector2Int>(); // Tamamlanmış düğümlerin yeniden incelenmesini engeller.
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>(); // Her düğüme hangi komşudan ulaşıldığını saklar.
        Dictionary<Vector2Int, float> gScore = new Dictionary<Vector2Int, float> { [startCell] = 0f }; // Başlangıçtan her düğüme bilinen en düşük maliyeti saklar.
        Dictionary<Vector2Int, float> fScore = new Dictionary<Vector2Int, float> { [startCell] = Heuristic(startCell, targetCell) }; // G maliyetini hedef tahminiyle birleştirip arama önceliğini saklar.
        int iterations = 0; // Aramanın kaç düğümü incelediğini sayar.

        while (openSet.Count > 0 && iterations < maxSearchIterations) // Hedef bulunana, seçenekler bitene veya güvenlik sınırına ulaşana kadar arar.
        { // while döngüsünün gövdesi burada başlar.
            iterations++; // Bu turda bir düğümün inceleneceğini sayaca ekler.
            Vector2Int current = GetLowestScoreNode(openSet, fScore); // Tahmini toplam maliyeti en düşük düğümü seçer.
            if (current == targetCell) return ReconstructPath(cameFrom, current, startCell); // Hedefe ulaşıldıysa ebeveynlerden yolu kurup döndürür.

            openSet.Remove(current); // Seçilen düğümü bekleyenler listesinden çıkarır.
            closedSet.Add(current); // Seçilen düğümü tamamlanmış düğümler listesine ekler.

            foreach (Vector2Int direction in Neighbors) // Sekiz yönün her birindeki komşu hücreyi inceler.
            { // foreach döngüsünün gövdesi burada başlar.
                Vector2Int neighbor = current + direction; // Yön ekleyerek komşu hücrenin grid koordinatını hesaplar.
                if (neighbor.x < minBounds.x || neighbor.x > maxBounds.x || neighbor.y < minBounds.y || neighbor.y > maxBounds.y) continue; // Belirlenen sanal arama alanının dışındaki hücreyi atlar.
                if (closedSet.Contains(neighbor) || IsBlocked(neighbor)) continue; // Daha önce tamamlanmış veya duvarla kaplı hücreyi atlar.
                if (IsDiagonal(direction) && CutsBlockedCorner(current, direction)) continue; // Çapraz giderken iki duvarın köşesinden geçilmesini engeller.

                float stepCost = IsDiagonal(direction) ? 1.41421356f : 1f; // Düz adım için 1, çapraz adım için karekök 2 maliyeti kullanır.
                float tentativeGScore = gScore[current] + stepCost; // Başlangıçtan komşuya yeni bulunan yol maliyetini hesaplar.
                if (gScore.TryGetValue(neighbor, out float knownGScore) && tentativeGScore >= knownGScore) continue; // Daha ucuz yol önceden biliniyorsa bu seçeneği atlar.

                cameFrom[neighbor] = current; // En iyi bulunan yolun önceki hücresini kaydeder.
                gScore[neighbor] = tentativeGScore; // Komşuya ulaşmanın en iyi bilinen maliyetini günceller.
                fScore[neighbor] = tentativeGScore + Heuristic(neighbor, targetCell); // Komşunun tahmini toplam maliyetini günceller.
                if (!openSet.Contains(neighbor)) openSet.Add(neighbor); // Komşu zaten beklemiyorsa incelenecekler listesine ekler.
            } // foreach döngüsünün gövdesi burada biter.
        } // while döngüsünün gövdesi burada biter.

        return path; // Hedef bulunamadıysa boş yol döndürür.
    } // FindPath metodunun gövdesi burada biter.

    private Vector2Int WorldToCell(Vector2 worldPosition) // Dünya konumunu grid koordinatına dönüştürür.
    { // WorldToCell metodunun gövdesi burada başlar.
        Vector2 relativePosition = (worldPosition - gridOrigin) / cellSize; // Konumu grid başlangıcına göre hücre birimlerine çevirir.
        return new Vector2Int(Mathf.FloorToInt(relativePosition.x), Mathf.FloorToInt(relativePosition.y)); // Hücre koordinatlarının tam sayı değerini döndürür.
    } // WorldToCell metodunun gövdesi burada biter.

    private Vector2 CellToWorld(Vector2Int cell) // Grid hücresinin merkezini dünya koordinatına dönüştürür.
    { // CellToWorld metodunun gövdesi burada başlar.
        return gridOrigin + new Vector2((cell.x + 0.5f) * cellSize, (cell.y + 0.5f) * cellSize); // Hücrenin merkez konumunu dünya koordinatında döndürür.
    } // CellToWorld metodunun gövdesi burada biter.

    private bool IsBlocked(Vector2Int cell) // Hücre merkezinde obstacleLayer'a ait collider bulunup bulunmadığını denetler.
    { // IsBlocked metodunun gövdesi burada başlar.
        Vector2 center = CellToWorld(cell); // Sorgulanacak hücrenin merkez noktasını hesaplar.
        float radius = Mathf.Max(0.01f, obstacleCheckRadius); // Physics2D sorgusunun yarıçapının sıfırdan büyük olmasını sağlar.
        return Physics2D.OverlapCircle(center, radius, obstacleLayer) != null; // Duvar collider'ı varsa hücreyi engelli kabul eder.
    } // IsBlocked metodunun gövdesi burada biter.

    private bool CutsBlockedCorner(Vector2Int current, Vector2Int diagonal) // Çapraz bir adımın duvar köşesinden kesip kesmediğini denetler.
    { // CutsBlockedCorner metodunun gövdesi burada başlar.
        Vector2Int horizontalCell = current + new Vector2Int(diagonal.x, 0); // Çapraz adımın yatay bitişik hücresini bulur.
        Vector2Int verticalCell = current + new Vector2Int(0, diagonal.y); // Çapraz adımın dikey bitişik hücresini bulur.
        return IsBlocked(horizontalCell) || IsBlocked(verticalCell); // Yatay veya dikey bitişik hücre kapalıysa çapraz geçişi engeller.
    } // CutsBlockedCorner metodunun gövdesi burada biter.

    private bool IsDiagonal(Vector2Int direction) // Komşu yönünün çapraz olup olmadığını belirler.
    { // IsDiagonal metodunun gövdesi burada başlar.
        return direction.x != 0 && direction.y != 0; // Her iki eksende de adım varsa yönü çapraz kabul eder.
    } // IsDiagonal metodunun gövdesi burada biter.

    private float Heuristic(Vector2Int from, Vector2Int to) // A* için çapraz hareketlere uygun hedef uzaklığı tahmini hesaplar.
    { // Heuristic metodunun gövdesi burada başlar.
        int dx = Mathf.Abs(from.x - to.x); // Hücreler arasındaki yatay adım farkını hesaplar.
        int dy = Mathf.Abs(from.y - to.y); // Hücreler arasındaki dikey adım farkını hesaplar.
        int diagonalSteps = Mathf.Min(dx, dy); // İki eksende birlikte gidilebilecek çapraz adım sayısını bulur.
        int straightSteps = Mathf.Abs(dx - dy); // Çapraz adımlardan sonra kalan düz adım sayısını bulur.
        return diagonalSteps * 1.41421356f + straightSteps; // Çapraz ve düz maliyetleri toplayarak tahmini yolu döndürür.
    } // Heuristic metodunun gövdesi burada biter.

    private Vector2Int GetLowestScoreNode(List<Vector2Int> openSet, Dictionary<Vector2Int, float> scores) // Bekleyen düğümler arasından en düşük f maliyetli olanı seçer.
    { // GetLowestScoreNode metodunun gövdesi burada başlar.
        Vector2Int bestNode = openSet[0]; // İlk düğümü geçici en iyi seçenek olarak alır.
        float bestScore = scores.TryGetValue(bestNode, out float initialScore) ? initialScore : float.PositiveInfinity; // İlk düğümün maliyeti yoksa sonsuz kabul eder.

        for (int index = 1; index < openSet.Count; index++) // Kalan bekleyen düğümlerin maliyetlerini inceler.
        { // for döngüsünün gövdesi burada başlar.
            Vector2Int candidate = openSet[index]; // Sıradaki düğümü aday olarak alır.
            float candidateScore = scores.TryGetValue(candidate, out float score) ? score : float.PositiveInfinity; // Adayın maliyeti yoksa sonsuz kabul eder.
            if (candidateScore < bestScore) // Aday şu ana kadarki en düşük maliyetten küçükse seçimi günceller.
            { // if koşulunun gövdesi burada başlar.
                bestNode = candidate; // Adayı en iyi düğüm yapar.
                bestScore = candidateScore; // En iyi düğümün maliyetini saklar.
            } // if koşulunun gövdesi burada biter.
        } // for döngüsünün gövdesi burada biter.

        return bestNode; // İncelenecek en düşük maliyetli düğümü döndürür.
    } // GetLowestScoreNode metodunun gövdesi burada biter.

    private List<Vector2> ReconstructPath(Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int current, Vector2Int start) // Bulunan hedef düğümden geriye giderek dünya koordinatlı yolu kurar.
    { // ReconstructPath metodunun gövdesi burada başlar.
        List<Vector2> path = new List<Vector2>(); // Hücre merkezlerinden oluşacak yolu saklamak için liste oluşturur.
        while (current != start) // Başlangıç hücresine ulaşana kadar ebeveyn bağlantılarını takip eder.
        { // while döngüsünün gövdesi burada başlar.
            path.Add(CellToWorld(current)); // Mevcut hücre merkezini yol listesine ekler.
            if (!cameFrom.TryGetValue(current, out Vector2Int previousCell)) return new List<Vector2>(); // Ebeveyn kaydı eksikse geçersiz yolu boş listeyle bildirir.
            current = previousCell; // Bir önceki hücreye giderek başlangıca doğru ilerler.
        } // while döngüsünün gövdesi burada biter.
        path.Reverse(); // Hedeften başlangıca biriken hücreleri başlangıçtan hedefe sıralar.
        return path; // Başlangıç hücresi hariç yol noktalarını döndürür.
    } // ReconstructPath metodunun gövdesi burada biter.
} // SimpleAStarPathfinder sınıfının gövdesi burada biter.
