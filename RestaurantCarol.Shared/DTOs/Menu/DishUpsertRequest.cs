using System.ComponentModel.DataAnnotations;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Shared.DTOs.Menu;

/// <summary>
/// Datele pentru adaugarea / modificarea unui preparat.
/// Aceleasi atribute de validare ruleaza in browser (EditForm) si pe server (ModelState).
/// </summary>
public class DishUpsertRequest
{
    [Required(ErrorMessage = "Denumirea este obligatorie.")]
    [StringLength(200, ErrorMessage = "Denumirea poate avea maxim 200 de caractere.")]
    [NoHtml(ErrorMessage = "Denumirea nu poate contine caracterele < sau >.")]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, 100000, ErrorMessage = "Pretul trebuie sa fie intre 0.01 si 100000 lei.")]
    public decimal Price { get; set; }

    [Range(1, 100000, ErrorMessage = "Portia trebuie sa fie intre 1 si 100000 g/ml.")]
    public int PortionSize { get; set; }

    [Range(0, 10000000, ErrorMessage = "Stocul trebuie sa fie intre 0 si 10000000 g/ml.")]
    public int TotalStock { get; set; }

    [StringLength(2000, ErrorMessage = "Descrierea poate avea maxim 2000 de caractere.")]
    [NoHtml(ErrorMessage = "Descrierea nu poate contine caracterele < sau >.")]
    public string? Description { get; set; }

    [Range(0, 100000, ErrorMessage = "Caloriile nu pot fi negative.")]
    public int? Calories { get; set; }

    [Range(0, 999.99, ErrorMessage = "Valoarea trebuie sa fie intre 0 si 999.99.")]
    public decimal? Fats { get; set; }

    [Range(0, 999.99, ErrorMessage = "Valoarea trebuie sa fie intre 0 si 999.99.")]
    public decimal? Carbohydrates { get; set; }

    [Range(0, 999.99, ErrorMessage = "Valoarea trebuie sa fie intre 0 si 999.99.")]
    public decimal? Proteins { get; set; }

    [Range(0, 999.99, ErrorMessage = "Valoarea trebuie sa fie intre 0 si 999.99.")]
    public decimal? Salt { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Alege o categorie.")]
    public int CategoryId { get; set; }

    /// <summary>
    /// Numele unei imagini din folderul images (ex: "pizza.png"), al unei imagini incarcate
    /// (ex: "upload-3f2a....png", intors de POST api/menu/dishes/image) sau null.
    /// Expresia regulata accepta doar un nume simplu de fisier: fara "/" sau "..",
    /// deci nu se poate indica un fisier din alt folder.
    /// </summary>
    [RegularExpression(@"^[a-zA-Z0-9_\-]{1,100}\.(png|jpg|jpeg|webp)$",
        ErrorMessage = "Imaginea trebuie sa fie un nume de fisier .png/.jpg/.jpeg/.webp.")]
    public string? ImageFileName { get; set; }

    public List<int> AllergenIds { get; set; } = new();
}
