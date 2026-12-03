using BodegaBuena.Data;

namespace BodegaBuena.Services;

public sealed class AdminAuth
{
    private readonly BodegaDb _db;
    public AdminAuth(BodegaDb db) => _db = db;

    public bool Verify(string? username, string? password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)) return false;
        using var conn = _db.Open();
        var hash = BodegaDb.Scalar<string>(conn, null, "SELECT password_hash FROM admins WHERE username = $u", ("$u", username.Trim()));
        if (string.IsNullOrEmpty(hash)) return false;
        try { return BCrypt.Net.BCrypt.Verify(password, hash); }
        catch (BCrypt.Net.SaltParseException) { return false; }
    }

    public bool ChangePassword(string username, string current, string next)
    {
        if (!Verify(username, current) || next.Length < 8) return false;
        using var conn = _db.Open();
        BodegaDb.Exec(conn, null, "UPDATE admins SET password_hash = $h, updated_at = $t WHERE username = $u",
            ("$h", BCrypt.Net.BCrypt.HashPassword(next, workFactor: 11)), ("$t", BodegaDb.Now()), ("$u", username));
        return true;
    }
}
