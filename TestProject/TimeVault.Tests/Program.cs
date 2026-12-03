using System;
using System.IO;
using TimeVault.Core.DataStructures;
using TimeVault.Core.Models;
using TimeVault.Core.Services.Hashing;
using TimeVault.Core.Services.Watcher;

class Program
{
    static int passed = 0;
    static int failed = 0;

    static void Assert(string name, bool condition, string msg = "")
    {
        if (condition) { Console.WriteLine($"✅ {name}"); passed++; }
        else { Console.WriteLine($"❌ {name}: {msg}"); failed++; }
    }

    static void Main()
    {
        Console.WriteLine("=== Testing TimeVault.Core ===\n");

        // Test 1: Models can be created and properties set
        Console.WriteLine("--- Models ---");
        var folder = new WatchedFolder
        {
            Id = "test-1",
            Path = @"C:\Test",
            IncludeSubdirectories = true,
            FileFilters = ".txt,.cs",
            AddedAt = DateTime.Now
        };
        Assert("WatchedFolder properties", folder.Id == "test-1" && folder.Path == @"C:\Test");

        var fileVer = new FileVersion
        {
            Id = "ver-1",
            FilePath = @"C:\Test\a.txt",
            Hash = "abc123",
            SizeBytes = 100,
            CreatedAt = DateTime.Now,
            VersionNumber = 1
        };
        Assert("FileVersion properties", fileVer.VersionNumber == 1);

        var changeEvt = new ChangeEvent
        {
            Id = "evt-1",
            WatchedFolderId = "folder-1",
            FilePath = @"C:\Test\a.txt",
            ChangeType = "Created",
            OccurredAt = DateTime.Now
        };
        Assert("ChangeEvent properties", changeEvt.ChangeType == "Created");

        // Test 2: LinkedQueue Enqueue/Dequeue
        Console.WriteLine("\n--- LinkedQueue ---");
        var queue = new LinkedQueue();
        Assert("Queue starts empty", queue.IsEmpty && queue.Count == 0);

        queue.Enqueue(new ChangeEvent { Id = "1", FilePath = @"C:\a.txt", ChangeType = "Created", OccurredAt = DateTime.Now });
        Assert("Enqueue increases count", queue.Count == 1 && !queue.IsEmpty);

        queue.Enqueue(new ChangeEvent { Id = "2", FilePath = @"C:\b.txt", ChangeType = "Modified", OccurredAt = DateTime.Now });
        Assert("Enqueue second item", queue.Count == 2);

        bool ok = queue.TryDequeue(out var evt1);
        Assert("TryDequeue first item", ok && evt1 != null && evt1.Id == "1" && queue.Count == 1);

        ok = queue.TryDequeue(out var evt2);
        Assert("TryDequeue second item", ok && evt2 != null && evt2.Id == "2" && queue.Count == 0);

        ok = queue.TryDequeue(out var evt3);
        Assert("TryDequeue empty returns false", !ok && evt3 == null);

        // Test 3: HashService
        Console.WriteLine("\n--- HashService ---");
        var hashService = new HashService();
        string testFile = Path.GetTempFileName();
        File.WriteAllText(testFile, "hello world");
        try
        {
            string hash = hashService.ComputeHash(testFile);
            Assert("ComputeHash returns 64-char hex", hash.Length == 64);
            Assert("ComputeHash is deterministic", hash == hashService.ComputeHash(testFile));
            Assert("VerifyFile works", hashService.VerifyFile(testFile, hash));
            Assert("AreEqual ignores case", hashService.AreEqual(hash.ToUpper(), hash.ToLower()));
        }
        finally
        {
            File.Delete(testFile);
        }

        // Test 4: WatcherService construction and validation
        Console.WriteLine("\n--- WatcherService ---");
        var testQueue = new LinkedQueue();
        var watcher = new WatcherService(testQueue);
        Assert("WatcherService constructs", watcher != null);

        // Test StartWatching with invalid folder (should throw)
        try
        {
            watcher.StartWatching(new WatchedFolder { Id = "bad", Path = @"C:\NonExistentFolder12345" });
            Assert("StartWatching throws for missing folder", false, "Should have thrown");
        }
        catch (DirectoryNotFoundException)
        {
            Assert("StartWatching throws DirectoryNotFoundException", true);
        }

        // Test StartWatching with null folder
        try
        {
            watcher.StartWatching(null!);
            Assert("StartWatching throws for null", false, "Should have thrown");
        }
        catch (ArgumentNullException)
        {
            Assert("StartWatching throws ArgumentNullException", true);
        }

        // Test StartWatching with empty Id
        try
        {
            watcher.StartWatching(new WatchedFolder { Id = "", Path = @"C:\Windows" });
            Assert("StartWatching throws for empty Id", false, "Should have thrown");
        }
        catch (ArgumentException)
        {
            Assert("StartWatching throws ArgumentException for empty Id", true);
        }

        // Test StopWatching/StopAll don't crash
        watcher.StopWatching("nonexistent");
        watcher.StopAll();
        Assert("StopWatching/StopAll no crash", true);

        Console.WriteLine($"\n=== Results: {passed} passed, {failed} failed ===");
        Environment.ExitCode = failed > 0 ? 1 : 0;
    }
}