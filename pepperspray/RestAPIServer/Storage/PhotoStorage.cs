using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

using Serilog;
using pepperspray.SharedServices;
using pepperspray.Utils;

namespace pepperspray.RestAPIServer.Storage
{
  internal class PhotoStorage: IDIService
  {
    internal class OversizeException : Exception { }
    internal class InvalidImageException : Exception { }

    internal const int MaxImageDimension = 16384;
    internal const long MaxImagePixels = 40000000L;

    internal static int FullsizeWidth = 1024, FullsizeHeight = 1024;
    internal static int ThumbnailWidth = 200, ThumbnailHeight = 200;

    private Configuration config;

    public void Inject()
    {
      this.config = DI.Get<Configuration>();
    }

    internal uint SizeLimit
    {
      get
      {
        return this.config.PhotoSizeLimit;
      }
    }

    internal string Save(Stream dataStream)
    {
      if (dataStream == null)
      {
        throw new ArgumentNullException(nameof(dataStream));
      }

      if (!dataStream.CanRead)
      {
        throw new ArgumentException("Photo stream must be readable.", nameof(dataStream));
      }

      byte[] uploadBytes;
      using (var memoryStream = new MemoryStream())
      {
        var buffer = new byte[81920];
        int bytesRead;
        long totalBytes = 0;

        while ((bytesRead = dataStream.Read(buffer, 0, buffer.Length)) > 0)
        {
          totalBytes += bytesRead;
          if (totalBytes > this.config.PhotoSizeLimit)
          {
            throw new OversizeException();
          }

          memoryStream.Write(buffer, 0, bytesRead);
        }

        uploadBytes = memoryStream.ToArray();
      }

      var hash = this.randomHash();
      var originalPath = this.filePath(hash);
      var thumbnailPath = this.filePath(hash, true);
      var directory = Path.GetDirectoryName(originalPath);
      var suffix = "." + Guid.NewGuid().ToString("N") + ".tmp";
      var temporaryOriginalPath = originalPath + suffix;
      var temporaryThumbnailPath = thumbnailPath + suffix;

      Directory.CreateDirectory(directory);

      try
      {
        using (var sourceStream = new MemoryStream(uploadBytes))
        using (var originalImage = Image.FromStream(sourceStream, true, true))
        {
          // Reject pathological dimensions before cloning or allocating resized bitmaps.
          // The compressed upload limit alone does not bound decoded image memory.
          if (originalImage.Width <= 0 || originalImage.Height <= 0
              || originalImage.Width > PhotoStorage.MaxImageDimension
              || originalImage.Height > PhotoStorage.MaxImageDimension
              || (long)originalImage.Width * originalImage.Height > PhotoStorage.MaxImagePixels)
          {
            throw new InvalidImageException();
          }

          using (var fullsizeImage = this.resizeImage(originalImage, PhotoStorage.FullsizeWidth, PhotoStorage.FullsizeHeight))
          using (var thumbnailImage = this.resizeImage(originalImage, PhotoStorage.ThumbnailWidth, PhotoStorage.ThumbnailHeight))
          {
            fullsizeImage.Save(temporaryOriginalPath, ImageFormat.Jpeg);
            thumbnailImage.Save(temporaryThumbnailPath, ImageFormat.Jpeg);
          }
        }

        // Both files are prepared before either becomes visible. The final
        // names are unique, and each same-directory move is atomic on Windows.
        File.Move(temporaryOriginalPath, originalPath);
        try
        {
          File.Move(temporaryThumbnailPath, thumbnailPath);
        }
        catch
        {
          this.deleteFileIfExists(originalPath);
          throw;
        }

        Log.Debug("Saved photo {hash} and thumbnail", hash);
        return hash;
      }
      finally
      {
        this.deleteFileIfExists(temporaryOriginalPath);
        this.deleteFileIfExists(temporaryThumbnailPath);
      }
    }

    internal void Delete(string hash)
    {
      if (String.IsNullOrWhiteSpace(hash) || !System.Text.RegularExpressions.Regex.IsMatch(hash, "^[a-fA-F0-9]{32}$"))
      {
        return;
      }

      this.deleteFileIfExists(this.filePath(hash));
      this.deleteFileIfExists(this.filePath(hash, true));
    }

    private string randomHash()
    {
      return Hashing.RandomToken();
    }

    private string filePath(string hash, bool isThumbnail = false)
    {
      return Path.Combine("peppersprayData", "photos", (isThumbnail ? "thumb_" + hash : hash) + ".jpg");
    }

    private void deleteFileIfExists(string path)
    {
      try
      {
        // File.Exists can return false for access and other I/O errors, which
        // makes a failed cleanup look like a successful missing-file check.
        // Delete directly and treat only an already-missing file as benign.
        File.Delete(path);
      }
      catch (FileNotFoundException)
      {
        // The file was already removed by another cleanup path.
      }
      catch (DirectoryNotFoundException)
      {
        // The storage directory has not been created or was already removed.
      }
      catch (Exception exception)
      {
        Log.Warning("Failed to remove photo file {path} ({exceptionType}).",
          path, exception.GetType().Name);
      }
    }

    public Image resizeImage(Image imgPhoto, int newWidth, int newHeight)
    {
      if (imgPhoto == null)
      {
        throw new ArgumentNullException(nameof(imgPhoto));
      }

      if (newWidth <= 0 || newHeight <= 0 || imgPhoto.Width <= 0 || imgPhoto.Height <= 0)
      {
        throw new ArgumentException("Image dimensions must be positive.");
      }

      var scale = Math.Min((double)newWidth / imgPhoto.Width, (double)newHeight / imgPhoto.Height);
      scale = Math.Min(1.0, scale);

      var destWidth = Math.Max(1, (int)Math.Round(imgPhoto.Width * scale));
      var destHeight = Math.Max(1, (int)Math.Round(imgPhoto.Height * scale));
      var bitmap = new Bitmap(destWidth, destHeight, PixelFormat.Format24bppRgb);

      try
      {
        var horizontalResolution = imgPhoto.HorizontalResolution;
        var verticalResolution = imgPhoto.VerticalResolution;
        if (horizontalResolution <= 0 || Single.IsNaN(horizontalResolution) || Single.IsInfinity(horizontalResolution))
        {
          horizontalResolution = 96;
        }
        if (verticalResolution <= 0 || Single.IsNaN(verticalResolution) || Single.IsInfinity(verticalResolution))
        {
          verticalResolution = 96;
        }

        bitmap.SetResolution(horizontalResolution, verticalResolution);
        using (var graphics = Graphics.FromImage(bitmap))
        {
          graphics.Clear(Color.White);
          graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
          graphics.DrawImage(imgPhoto, 0, 0, destWidth, destHeight);
        }

        return bitmap;
      }
      catch
      {
        bitmap.Dispose();
        throw;
      }
    }
  }
}
