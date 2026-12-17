namespace BonfireSms.Core.Models;

public class Cadet
{
    public int Id { get; set; }
    public string Firstname { get; set; } = "";
    public string Surname { get; set; } = "";
    public string Rank { get; set; } = "";
    public DateOnly? Birthday { get; set; }
    public string Classification { get; set; } = "";
    public string Flight { get; set; } = "";
    public string CIN { get; set; } = "";

    public List<CadetQualification> Qualifications { get; set; } = [];
    public List<WeaponsHandlingTest> WeaponsHandlingTests { get; set; } = [];
}
