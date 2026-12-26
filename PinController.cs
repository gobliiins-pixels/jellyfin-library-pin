using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.LibraryPin;

[ApiController]
[Route("LibraryPin")]
[Authorize]
public class PinController : ControllerBase
{
    internal static readonly SemaphoreSlim Sync = new(1, 1);
    internal static volatile bool Applied;
    private static readonly Dictionary<string, (int Count, DateTime Until)> Attempts = new();
    private readonly IUserManager users;

    private static byte[] Derive(string pin, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(pin, salt, 210000, HashAlgorithmName.SHA256, 32);
    [HttpGet("settings")]
    public async Task<IActionResult> Settings()
    {
        if (!User.IsInRole("Administrator")) return Forbid();
        await Sync.WaitAsync();
        try {
            var c = Plugin.Instance!.Configuration;
            return Ok(new { c.LibraryIds, c.Locked, Applied, configured = c.Hash.Length > 0 });
        } finally { Sync.Release(); }
    }
    [HttpGet("libraries")]
    public IActionResult Libraries()
    {
        if (!User.IsInRole("Administrator")) return Forbid();
        return Ok(libraries.GetVirtualFolders().Select(f => new { id = f.ItemId, name = f.Name }).ToArray());
    }
    [HttpPost("configure")]
    public async Task<IActionResult> Configure(ConfigRequest r)
    {
        if (!User.IsInRole("Administrator")) return Forbid();
        await Sync.WaitAsync();
        try {
            var c = Plugin.Instance!.Configuration;
            if (c.Locked || c.Snapshots.Count != 0) return Conflict("Desbloqueia primeiro.");
            if (r.Pin is not null && (r.Pin.Length < 4 || r.Pin.Length > 12 || !r.Pin.All(char.IsAsciiDigit))) return BadRequest("PIN inválido");
            if (r.LibraryIds is null || r.LibraryIds.Any(x => !Guid.TryParse(x, out _))) return BadRequest("IDs inválidos");
            var roots = libraries.GetVirtualFolders().Select(f => Guid.Parse(f.ItemId)).ToHashSet();
            if (r.LibraryIds.Any(x => !roots.Contains(Guid.Parse(x)))) return BadRequest("Biblioteca inexistente.");
            if (r.Pin is not null) {
                var salt = RandomNumberGenerator.GetBytes(16);
                c.Salt = Convert.ToBase64String(salt);
                c.Hash = Convert.ToBase64String(Derive(r.Pin, salt));
            }
            c.LibraryIds = r.LibraryIds.Distinct().ToArray();
            Plugin.Instance.SaveConfiguration();
            return Ok(new { saved = true });
        } finally { Sync.Release(); }
    }
    [HttpPost("toggle")]
    public async Task<IActionResult> Toggle(PinRequest r)
    {
        if (!User.IsInRole("Administrator")) return Forbid();
        await Sync.WaitAsync();
        try {
            var p = Plugin.Instance!;
            var c = p.Configuration;
            var key = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "admin";
            var now = DateTime.UtcNow;
            var a = Attempts.GetValueOrDefault(key);
            if (a.Until <= now) a = (0, now.AddMinutes(5));
            if (a.Count >= 5) return StatusCode(429);
            bool valid = false;
            try {
                valid = r.Pin?.Length is >= 4 and <= 12 && c.Hash.Length > 0 &&
                  CryptographicOperations.FixedTimeEquals(Derive(r.Pin, Convert.FromBase64String(c.Salt)), Convert.FromBase64String(c.Hash));
            } catch (FormatException) { }
            if (!valid) { Attempts[key] = (a.Count + 1, a.Until); return BadRequest(new { error = "PIN inválido" }); }
            Attempts.Remove(key);
            if (r.Locked.HasValue && r.Locked.Value == c.Locked) return Ok(new { c.Locked });
            if (!c.Locked) {
                if (c.LibraryIds.Length == 0) return BadRequest("Seleciona bibliotecas.");
                if (users.GetUsers().Any(u => users.GetUserDto(u).Policy.BlockedMediaFolders?.Length > 0)) return BadRequest(new { error = "Existem restrições BlockedMediaFolders incompatíveis." });
                if (c.Snapshots.Count == 0) {
                    c.Snapshots = users.GetUsers()
                      .Select(u => { var policy = users.GetUserDto(u).Policy; return new UserAccessSnapshot { UserId = u.Id, AllFolders = policy.EnableAllFolders, Folders = policy.EnabledFolders }; }).ToList();
                }
                Applied = false;
                c.Locked = true;
                p.SaveConfiguration(); // Persist original permissions before modifying any user.
                await ApplyLocked(c);
                Applied = true;
            } else {
                Applied = false;
                await Restore(c);
                c.Locked = false;
                c.Snapshots.Clear();
                p.SaveConfiguration();
            }
            return Ok(new { c.Locked });
        } finally { Sync.Release(); }
    }
    internal async Task ApplyLocked(PinConfiguration c)
    {
        var blocked = c.LibraryIds.Select(Guid.Parse).ToHashSet();
        foreach (var s in c.Snapshots) {
            var u = users.GetUserById(s.UserId);
            if (u is null) continue;
            var policy = users.GetUserDto(u).Policy;
            var folders = s.AllFolders ? users.GetUserDto(u).Policy.EnabledFolders : s.Folders;
            if (s.AllFolders) {
                // All libraries are represented by EnableAllFolders. Obtain the actual roots via library manager.
                folders = libraries.GetVirtualFolders().Select(f => Guid.Parse(f.ItemId)).ToArray();
            }
            var allowed = folders.Where(id => !blocked.Contains(id)).ToArray();
            if (!policy.EnableAllFolders && policy.EnabledFolders.Order().SequenceEqual(allowed.Order())) continue;
            policy.EnableAllFolders = false;
            policy.EnabledFolders = allowed;
            await users.UpdatePolicyAsync(s.UserId, policy);
        }
    }
    internal async Task Restore(PinConfiguration c)
    {
        foreach (var s in c.Snapshots) {
            var u = users.GetUserById(s.UserId);
            if (u is null) continue;
            var policy = users.GetUserDto(u).Policy;
            policy.EnableAllFolders = s.AllFolders;
            policy.EnabledFolders = s.Folders;
            await users.UpdatePolicyAsync(s.UserId, policy);
        }
    }
    private readonly ILibraryManager libraries = null!;
    public PinController(IUserManager users, ILibraryManager libraries) { this.users = users; this.libraries = libraries; }
}
public record PinRequest(string? Pin, bool? Locked = null);
public record ConfigRequest(string? Pin, string[] LibraryIds);









