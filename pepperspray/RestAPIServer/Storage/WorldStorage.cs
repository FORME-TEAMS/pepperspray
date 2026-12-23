using System;
using System.Collections.Generic;
using System.IO;

using Serilog;

namespace pepperspray.RestAPIServer.Storage
{
  internal class WorldStorage
  {
    internal sealed class OversizeException : Exception { }

    internal const long MaxWorldSizeBytes = 64L * 1024L * 1024L;
    private static string defaultWorldUid = "2";

    private readonly uint worldCacheCapacity;
    private readonly Dictionary<string, byte[]> worldCache = new Dictionary<string, byte[]>();
    private readonly List<string> worldCacheKeys = new List<string>();
    private readonly object storageSync = new object();

    internal WorldStorage(uint cacheCapacity)
    {
      Log.Debug("Created WorldStorage with capacity {capacity}", cacheCapacity);
      this.worldCacheCapacity = cacheCapacity;
    }

    internal byte[] GetWorldData(string uid)
    {
      var path = this.worldPath(uid);
      Log.Debug("WorldStorage request world with {uid}/{path}", uid, path);

      lock (this.storageSync)
      {
        byte[] cached;
        if (this.worldCache.TryGetValue(path, out cached))
        {
          this.touchWorldCacheKey(path);
          Log.Verbose("Returning world data for {path} from cache", path);
          return cached;
        }

        if (File.Exists(path))
        {
          var bytes = File.ReadAllBytes(path);
          this.cacheWorld(path, bytes);
          Log.Verbose("Returning world data for {path} from disk", path);
          return bytes;
        }
      }

      // Preserve the legacy fallback to the default world, but fail clearly
      // if even the default world asset has not been installed. The old
      // recursive implementation would recurse forever in that situation.
      if (!uid.Equals(WorldStorage.defaultWorldUid, StringComparison.Ordinal))
      {
        return this.GetWorldData(WorldStorage.defaultWorldUid);
      }

      throw new FileNotFoundException("The default Pepperspray world asset is missing.", path);
    }

    internal void SaveWorldData(string uid, Stream dataStream)
    {
      if (dataStream == null)
      {
        throw new ArgumentNullException(nameof(dataStream));
      }

      if (!dataStream.CanRead)
      {
        throw new ArgumentException("World data stream must be readable.", nameof(dataStream));
      }

      var path = this.worldPath(uid);
      var directory = Path.GetDirectoryName(path);
      var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
      Log.Debug("WorldStorage saving world with {uid}/{path}", uid, path);

      byte[] worldData;
      using (var memoryStream = new MemoryStream())
      {
        // Bound world uploads before allocating the final in-memory copy.
        // Multipart parsing has already produced the request stream, but this
        // prevents a second unbounded allocation and oversized disk writes.
        var buffer = new byte[81920];
        long totalBytes = 0;
        int bytesRead;
        while ((bytesRead = dataStream.Read(buffer, 0, buffer.Length)) > 0)
        {
          totalBytes += bytesRead;
          if (totalBytes > WorldStorage.MaxWorldSizeBytes)
          {
            throw new OversizeException();
          }

          memoryStream.Write(buffer, 0, bytesRead);
        }

        worldData = memoryStream.ToArray();
      }

      Directory.CreateDirectory(directory);

      try
      {
        // Write beside the destination, then atomically replace it. A failed
        // upload must not delete or truncate the last valid world file.
        File.WriteAllBytes(temporaryPath, worldData);

        lock (this.storageSync)
        {
          if (File.Exists(path))
          {
            File.Replace(temporaryPath, path, null);
          }
          else
          {
            File.Move(temporaryPath, path);
          }

          this.cacheWorld(path, worldData);
        }

        Log.Verbose("Saved world for {path} to disk", path);
      }
      finally
      {
        if (File.Exists(temporaryPath))
        {
          File.Delete(temporaryPath);
        }
      }
    }

    internal string WorldName(string uid)
    {
      uint parsedUid;
      if (String.IsNullOrWhiteSpace(uid) || !UInt32.TryParse(uid, out parsedUid))
      {
        throw new ArgumentException("World uid must be a numeric character identifier.", nameof(uid));
      }

      if (uid.Equals(WorldStorage.defaultWorldUid, StringComparison.Ordinal))
      {
        return "default.world";
      }

      return Utils.Hashing.Md5(uid) + ".world";
    }

    private void cacheWorld(string path, byte[] bytes)
    {
      this.worldCache[path] = bytes;
      this.touchWorldCacheKey(path);
      this.cleanupWorldCache();
    }

    private void touchWorldCacheKey(string key)
    {
      if (this.worldCacheKeys.Contains(key))
      {
        this.worldCacheKeys.Remove(key);
      }

      this.worldCacheKeys.Insert(0, key);
      Log.Verbose("Touching world at {path}, new order is {keys}", key, this.worldCacheKeys);
    }

    private void cleanupWorldCache()
    {
      for (int i = this.worldCacheKeys.Count - 1; i >= 0 && (uint)i >= this.worldCacheCapacity; i--)
      {
        var key = this.worldCacheKeys[i];
        this.worldCache.Remove(key);
        this.worldCacheKeys.RemoveAt(i);
        Log.Verbose("Removed world {path} from cache due to exceeding capacity", key);
      }
    }

    private string worldPath(string uid)
    {
      return Path.Combine(RestAPIServerListener.worldDirectoryPath, this.WorldName(uid));
    }
  }
}
