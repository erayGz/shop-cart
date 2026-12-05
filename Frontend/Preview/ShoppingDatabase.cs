using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Sepet.Components;

namespace Sepet.Preview;

internal sealed class ShoppingDatabase(string path)
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var db = Open();
        using var command = Command(db, """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS lists (
                code TEXT PRIMARY KEY,
                name TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS items (
                list_code TEXT NOT NULL REFERENCES lists(code),
                id TEXT NOT NULL,
                name TEXT NOT NULL,
                purchased INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (list_code, id)
            );
            """);
        command.ExecuteNonQuery();

        using var seed = db.BeginTransaction();
        AddColumnIfMissing(db, seed, "details", "ALTER TABLE items ADD COLUMN details TEXT");
        AddColumnIfMissing(db, seed, "removed", "ALTER TABLE items ADD COLUMN removed INTEGER NOT NULL DEFAULT 0");

        var sample = ListCollection.WithSample().Entries[0];
        using var insertSample = Command(db,
            "INSERT INTO lists (code,name) VALUES ($code,$name) ON CONFLICT(code) DO NOTHING",
            ("$code", sample.Code), ("$name", sample.Name));
        insertSample.Transaction = seed;
        if (insertSample.ExecuteNonQuery() == 1)
        {
            foreach (var item in sample.Items)
            {
                using var insertItem = Command(db, """
                    INSERT INTO items (list_code,id,name,purchased) VALUES ($code,$id,$name,$purchased)
                    """, ("$code", sample.Code), ("$id", item.Id.ToString()), ("$name", item.Name), ("$purchased", item.IsPurchased));
                insertItem.Transaction = seed;
                insertItem.ExecuteNonQuery();
            }
        }
        seed.Commit();
    }

    private static void AddColumnIfMissing(SqliteConnection db, SqliteTransaction transaction, string name, string sql)
    {
        using var column = Command(db, "SELECT count(*) FROM pragma_table_info('items') WHERE name = $name", ("$name", name));
        column.Transaction = transaction;
        if (Convert.ToInt64(column.ExecuteScalar()) > 0)
        {
            return;
        }
        using var migration = Command(db, sql);
        migration.Transaction = transaction;
        migration.ExecuteNonQuery();
    }

    public ShoppingBoard Create(string name)
    {
        using var db = Open();
        while (true)
        {
            var code = RandomNumberGenerator.GetString(Alphabet, 12);
            using var command = Command(db,
                "INSERT INTO lists (code,name) VALUES ($code,$name) ON CONFLICT(code) DO NOTHING",
                ("$code", code), ("$name", name));
            if (command.ExecuteNonQuery() == 1)
            {
                return new ShoppingBoard(code, name, []);
            }
        }
    }

    public ShoppingBoard? Read(string code)
    {
        using var db = Open();
        using var command = Command(db, """
            SELECT l.name,i.id,i.name,i.purchased,i.details FROM lists l
            LEFT JOIN items i ON l.code = i.list_code AND i.removed = 0
            WHERE l.code = $code ORDER BY i.rowid
            """, ("$code", code));
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var board = new ShoppingBoard(code, reader.GetString(0), []);
        do
        {
            if (!reader.IsDBNull(1))
            {
                board.Items.Add(new ShoppingItem(Guid.Parse(reader.GetString(1)), reader.GetString(2),
                    reader.GetBoolean(3), ReadDetails(reader, 4)));
            }
        } while (reader.Read());
        return board;
    }

    public int Add(string code, Guid id, AddProduct product)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        using var insert = Command(db, """
            INSERT INTO items (list_code,id,name,details)
            SELECT code,$id,$name,$details FROM lists WHERE code = $code
            ON CONFLICT(list_code,id) DO NOTHING
            """, ("$code", code), ("$id", id.ToString()), ("$name", product.Name),
            ("$details", product.Details is null ? DBNull.Value : JsonSerializer.Serialize(product.Details)));
        insert.Transaction = transaction;
        insert.ExecuteNonQuery();
        using var lookup = Command(db, "SELECT name,details FROM items WHERE list_code = $code AND id = $id",
            ("$code", code), ("$id", id.ToString()));
        lookup.Transaction = transaction;
        AddProduct? stored;
        using (var reader = lookup.ExecuteReader())
        {
            stored = reader.Read() ? new AddProduct(reader.GetString(0), ReadDetails(reader, 1)) : null;
        }
        transaction.Commit();
        return stored is null ? 404 : stored == product ? 204 : 409;
    }

    private static ProductDetails? ReadDetails(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : JsonSerializer.Deserialize<ProductDetails>(reader.GetString(ordinal));

    public bool SetPurchased(string code, Guid id, bool isPurchased)
    {
        using var db = Open();
        using var command = Command(db, """
            UPDATE items SET purchased = $purchased WHERE list_code = $code AND id = $id AND removed = 0
            """, ("$purchased", isPurchased), ("$code", code), ("$id", id.ToString()));
        return command.ExecuteNonQuery() == 1;
    }

    public bool SetRemoved(string code, Guid id, bool isRemoved)
    {
        using var db = Open();
        using var command = Command(db, """
            UPDATE items SET removed = $removed WHERE list_code = $code AND id = $id
            """, ("$removed", isRemoved), ("$code", code), ("$id", id.ToString()));
        return command.ExecuteNonQuery() == 1;
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            DefaultTimeout = 5
        }.ToString());
        db.Open();
        return db;
    }

    private static SqliteCommand Command(SqliteConnection db, string sql, params (string Name, object Value)[] parameters)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
        return command;
    }
}
