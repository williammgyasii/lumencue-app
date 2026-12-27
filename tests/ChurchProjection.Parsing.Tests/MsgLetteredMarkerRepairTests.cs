using ChurchProjection.Infrastructure.Data;
using Dapper;
using Microsoft.Data.Sqlite;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class MsgLetteredMarkerRepairTests
{
    private static async Task<SqliteConnection> DatabaseWithAsync(params (string Translation, int Verse, string Text)[] rows)
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await conn.ExecuteAsync("""
            CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT);
            CREATE TABLE scriptures (
                id INTEGER PRIMARY KEY AUTOINCREMENT, translation TEXT NOT NULL, book TEXT NOT NULL,
                chapter INTEGER NOT NULL, verse_start INTEGER NOT NULL, verse_end INTEGER, text TEXT NOT NULL,
                api_bible_id TEXT, cached_at TEXT NOT NULL DEFAULT (datetime('now')),
                updated_at TEXT NOT NULL DEFAULT (datetime('now')));
            """);
        foreach (var (translation, verse, text) in rows)
            await conn.ExecuteAsync(
                "INSERT INTO scriptures (translation, book, chapter, verse_start, text) VALUES (@translation, '1 Thessalonians', 1, @verse, @text)",
                new { translation, verse, text });
        return conn;
    }

    private static Task<IEnumerable<(int Verse, string Text)>> VersesAsync(SqliteConnection conn, string translation)
        => conn.QueryAsync<(int, string)>(
            "SELECT verse_start, text FROM scriptures WHERE translation = @translation ORDER BY verse_start", new { translation });

    [Fact]
    public async Task Repair_GivesEachMsgVerseItsOwnBlock()
    {
        await using var conn = await DatabaseWithAsync(
            ("MSG", 1, "Greetings. [2-5a] It is clear to us. [5b-6] You paid attention."),
            ("MSG", 7, "Do you know"));

        await DatabaseService.RepairLetteredMsgMarkersOnceAsync(conn);

        Assert.Equal(
            [(1, "Greetings."), (2, "It is clear to us."), (3, "It is clear to us."), (4, "It is clear to us."),
             (5, "It is clear to us."), (6, "You paid attention."), (7, "Do you know")],
            await VersesAsync(conn, "MSG"));
    }

    [Fact]
    public async Task Repair_LeavesOtherTranslationsAlone()
    {
        await using var conn = await DatabaseWithAsync(("AMP", 1, "Grace [2] to you"));

        await DatabaseService.RepairLetteredMsgMarkersOnceAsync(conn);

        Assert.Equal([(1, "Grace [2] to you")], await VersesAsync(conn, "AMP"));
    }

    [Fact]
    public async Task Repair_RunsOnlyOnce()
    {
        await using var conn = await DatabaseWithAsync(("MSG", 1, "One. [2] Two."));
        await DatabaseService.RepairLetteredMsgMarkersOnceAsync(conn);
        await conn.ExecuteAsync("UPDATE scriptures SET text = 'Edited. [3] Three.' WHERE verse_start = 1");

        await DatabaseService.RepairLetteredMsgMarkersOnceAsync(conn);

        Assert.Equal([(1, "Edited. [3] Three."), (2, "Two.")], await VersesAsync(conn, "MSG"));
    }
}
