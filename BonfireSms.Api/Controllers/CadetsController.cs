using BonfireSms.Api.Data;
using BonfireSms.Core.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BonfireSms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CadetsController(BonfireDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<Cadet>>> GetAll([FromQuery] string? search, CancellationToken cancellationToken)
    {
        var query = db.Cadets
            .AsNoTracking()
            .Include(c => c.Qualifications)
            .Include(c => c.WeaponsHandlingTests)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.Firstname.ToLower().Contains(term) ||
                c.Surname.ToLower().Contains(term) ||
                c.Rank.ToLower().Contains(term) ||
                c.Flight.ToLower().Contains(term) ||
                c.Classification.ToLower().Contains(term) ||
                c.CIN.ToLower().Contains(term));
        }

        var cadets = await query
            .OrderBy(c => c.Surname)
            .ThenBy(c => c.Firstname)
            .ToListAsync(cancellationToken);

        return Ok(cadets);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Cadet>> GetById(int id, CancellationToken cancellationToken)
    {
        var cadet = await db.Cadets
            .AsNoTracking()
            .Include(c => c.Qualifications)
            .Include(c => c.WeaponsHandlingTests)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (cadet is null)
            return NotFound();

        return Ok(cadet);
    }

    [HttpPost]
    public async Task<ActionResult<Cadet>> Create([FromBody] Cadet cadet, CancellationToken cancellationToken)
    {
        cadet.Id = 0;

        foreach (var qualification in cadet.Qualifications)
        {
            qualification.Id = 0;
            qualification.CadetId = 0;
        }

        foreach (var test in cadet.WeaponsHandlingTests)
        {
            test.Id = 0;
            test.CadetId = 0;
        }

        db.Cadets.Add(cadet);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = cadet.Id }, cadet);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<Cadet>> Update(int id, [FromBody] Cadet input, CancellationToken cancellationToken)
    {
        var existing = await db.Cadets
            .Include(c => c.Qualifications)
            .Include(c => c.WeaponsHandlingTests)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (existing is null)
            return NotFound();

        existing.Firstname = input.Firstname;
        existing.Surname = input.Surname;
        existing.Rank = input.Rank;
        existing.Birthday = input.Birthday;
        existing.Classification = input.Classification;
        existing.Flight = input.Flight;
        existing.CIN = input.CIN;

        ReplaceChildCollections(existing, input);

        await db.SaveChangesAsync(cancellationToken);

        return Ok(existing);
    }

    [HttpPost("upsert")]
    public async Task<ActionResult<Cadet>> Upsert([FromBody] Cadet input, CancellationToken cancellationToken)
    {
        Cadet? existing = null;

        if (!string.IsNullOrWhiteSpace(input.CIN))
        {
            existing = await db.Cadets
                .Include(c => c.Qualifications)
                .Include(c => c.WeaponsHandlingTests)
                .FirstOrDefaultAsync(c => c.CIN == input.CIN, cancellationToken);
        }
        else
        {
            existing = await db.Cadets
                .Include(c => c.Qualifications)
                .Include(c => c.WeaponsHandlingTests)
                .FirstOrDefaultAsync(c =>
                    c.Firstname == input.Firstname &&
                    c.Surname == input.Surname &&
                    c.Birthday == input.Birthday, cancellationToken);
        }

        if (existing is null)
        {
            input.Id = 0;
            foreach (var qualification in input.Qualifications)
            {
                qualification.Id = 0;
                qualification.CadetId = 0;
            }
            foreach (var test in input.WeaponsHandlingTests)
            {
                test.Id = 0;
                test.CadetId = 0;
            }

            db.Cadets.Add(input);
            await db.SaveChangesAsync(cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id = input.Id }, input);
        }

        existing.Firstname = input.Firstname;
        existing.Surname = input.Surname;
        existing.Rank = input.Rank;
        existing.Birthday = input.Birthday;
        existing.Classification = input.Classification;
        existing.Flight = input.Flight;
        existing.CIN = input.CIN;

        ReplaceChildCollections(existing, input);

        await db.SaveChangesAsync(cancellationToken);

        return Ok(existing);
    }

    private void ReplaceChildCollections(Cadet existing, Cadet input)
    {
        db.CadetQualifications.RemoveRange(existing.Qualifications);
        existing.Qualifications = input.Qualifications.Select(q => new CadetQualification
        {
            CadetId = existing.Id,
            Name = q.Name,
            DateAwarded = q.DateAwarded,
            DateExpires = q.DateExpires,
        }).ToList();

        db.WeaponsHandlingTests.RemoveRange(existing.WeaponsHandlingTests);
        existing.WeaponsHandlingTests = input.WeaponsHandlingTests.Select(w => new WeaponsHandlingTest
        {
            CadetId = existing.Id,
            Category = w.Category,
            Date = w.Date,
            Expires = w.Expires,
            AwardedBy = w.AwardedBy,
            Revoked = w.Revoked,
            RevokedBy = w.RevokedBy
        }).ToList();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var existing = await db.Cadets.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (existing is null)
            return NotFound();

        db.Cadets.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
