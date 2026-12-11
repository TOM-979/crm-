using CRM7Canales.Models.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CRM7Canales.Tests;

// Cada prueba usa su propia base SQLite en memoria.
public abstract class BaseDePrueba : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    protected readonly ApplicationDbContext Db;

    protected BaseDePrueba()
    {
        _conn.Open();
        Db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_conn).Options);
        Db.Database.EnsureCreated();
    }

    public void Dispose() { Db.Dispose(); _conn.Dispose(); }
}
