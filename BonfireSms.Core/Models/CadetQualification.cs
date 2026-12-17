namespace BonfireSms.Core.Models;

public class CadetQualification
{
    public int Id { get; set; }
    public int CadetId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly? DateAwarded { get; set; }
    public DateOnly? DateExpires { get; set; }
}
