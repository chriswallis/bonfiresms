namespace BonfireSms.Core.Models;

public class WeaponsHandlingTest
{
    public int Id { get; set; }
    public int CadetId { get; set; }
    public string Category { get; set; } = "";
    public DateOnly? Date { get; set; }
    public DateOnly? Expires { get; set; }
    public string AwardedBy { get; set; } = "";
    public string Revoked { get; set; } = "";
    public string RevokedBy { get; set; } = "";
}
