using CourseConnect.Data;
using CourseConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Services;

public interface ISettingsService
{
    Task<bool> GetBoolAsync(string key, bool defaultValue);
    Task SetBoolAsync(string key, bool value);
}

public class SettingsService : ISettingsService
{
    private readonly ApplicationDbContext _db;

    public SettingsService(ApplicationDbContext db) => _db = db;

    public async Task<bool> GetBoolAsync(string key, bool defaultValue)
    {
        var s = await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Key == key);
        return s != null && bool.TryParse(s.Value, out var v) ? v : defaultValue;
    }

    public async Task SetBoolAsync(string key, bool value)
    {
        var s = await _db.PlatformSettings.FirstOrDefaultAsync(x => x.Key == key);
        if (s == null) _db.PlatformSettings.Add(new PlatformSetting { Key = key, Value = value.ToString() });
        else s.Value = value.ToString();
        await _db.SaveChangesAsync();
    }
}
