using System;
using System.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;
using System.Text;
using System.IO;
using System.Threading.Tasks;

using Serilog;
using Newtonsoft.Json;
using HttpMultipartParser;
using WatsonWebserver;
using pepperspray.Utils;
using pepperspray.RestAPIServer.Services;
using pepperspray.RestAPIServer.Storage;
using pepperspray.SharedServices;
using pepperspray.LoginServer;

namespace pepperspray.RestAPIServer.Controllers
{
  internal class PhotoController
  {
    private Configuration config = DI.Get<Configuration>();
    private CharacterService characterService = DI.Get<CharacterService>();
    private PhotoService photoService = DI.Get<PhotoService>();
    private PhotoStorage storage = DI.Get<PhotoStorage>();
    private LoginServerListener loginServer = DI.Get<LoginServerListener>();
    // Watson has already materialized the request body by the time this
    // handler runs. This gate bounds concurrent multipart parsing, image
    // decoding, file writes and persistence work within the controller.
    private readonly SemaphoreSlim uploadGate = new SemaphoreSlim(4, 4);

    internal PhotoController(Server s)
    {
      s.StaticRoutes.Add(HttpMethod.POST, "/upload2.php", this.Upload);
      s.StaticRoutes.Add(HttpMethod.POST, "/setavatar", this.SetAvatar);
      s.StaticRoutes.Add(HttpMethod.POST, "/deletephoto", this.DeletePhoto);
      s.DynamicRoutes.Add(HttpMethod.GET, new Regex("^/photos/([a-fA-F0-9]{32})\\.jpg$"), this.DownloadPhoto);
    }

    internal HttpResponse DownloadPhoto(HttpRequest req)
    {
      if (this.config.StaticsRedirection.Enabled)
      {
        return req.RedirectionResponse(this.config.StaticsRedirection.Host + req.RawUrlWithoutQuery);
      }
      else
      {
        var prefix = "/photos/";
        var suffix = ".jpg";
        var imageFile = req.RawUrlWithoutQuery.Substring(prefix.Length, req.RawUrlWithoutQuery.Length - prefix.Length - suffix.Length);
        var filePath = Path.Combine("peppersprayData", "photos", imageFile + ".jpg");

        // Do not rely on File.Exists before opening: the file can be
        // removed between the check and ReadAllBytes (TOCTOU race).
        try
        {
          using (var photoStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
          using (var memoryStream = new MemoryStream())
          {
            photoStream.CopyTo(memoryStream);
            return new HttpResponse(req, 200, null, "image/jpg", memoryStream.ToArray());
          }
        }
        catch (FileNotFoundException)
        {
          return req.FailureResponse();
        }
        catch (DirectoryNotFoundException)
        {
          return req.FailureResponse();
        }
      }
    }

    internal HttpResponse Upload(HttpRequest req)
    {
      // Fail fast rather than allowing an unbounded number of uploads to
      // perform expensive parsing and image work at the same time.
      if (!this.uploadGate.Wait(0))
      {
        return new HttpResponse(req, 503, null);
      }

      uint uid = 0;
      try
      {
        var header = req.ContentType;
        var parser = new MultipartFormDataParser(new MemoryStream(req.Data), req.GetMultipartBoundary(), Encoding.UTF8);
        uid = Convert.ToUInt32(parser.GetParameterValue("uid"));
        var token = parser.GetParameterValue("token");
        var slot = parser.GetParameterValue("slot");
        var character = this.characterService.FindAndAuthorize(token, Convert.ToUInt32(uid));

        var slotId = Convert.ToUInt32(slot);
        if (slotId > character.NumberOfSlots)
        {
          Log.Warning("Client {endpoint} failed to upload photo: slot out of range ({slot})!", req.GetEndpoint(), slot);
          return req.TextResponse("limit=");
        }

        if (parser.Files.Count() < 1)
        {
          Log.Warning("Client {ip}:{port} failed to provide file for Photo upload", req.SourceIp, req.SourcePort);
          return req.FailureResponse();
        }

        var file = parser.Files[0];
        if (file.Data.Length > this.storage.SizeLimit)
        {
          Log.Warning("Client {endpoint} failed to upload photo: over size limit {size}", req.GetEndpoint(), file.Data.Length);
          return req.TextResponse("limit=" + this.storage.SizeLimit);
        }
        else
        {
          Log.Information("Uploading photo for {uid}, slot {slot} from client {ip}:{port}", uid, slot, req.SourceIp, req.SourcePort);
          var hash = this.storage.Save(file.Data);
          string previousHash;
          try
          {
            // Only a failed database mutation makes the newly written image
            // an orphan. Once SetPhoto commits, never delete the new hash as
            // compensation for a later, best-effort cleanup failure.
            previousHash = this.photoService.SetPhoto(token, uid, slot, hash);
          }
          catch
          {
            this.storage.Delete(hash);
            throw;
          }

          if (!String.IsNullOrWhiteSpace(previousHash) && !previousHash.Equals(hash, StringComparison.Ordinal))
          {
            try
            {
              if (!this.photoService.IsPhotoHashReferenced(previousHash))
              {
                this.storage.Delete(previousHash);
              }
            }
            catch (Exception cleanupException)
            {
              // The replacement is already committed. Keep serving the new
              // photo and leave the old asset for a later cleanup pass.
              Log.Warning("Photo replacement committed but old asset cleanup failed ({exceptionType}).",
                cleanupException.GetType().Name);
            }
          }

          return req.TextResponse("ok=" + hash);
        }
      }
      catch (Exception e)
      {
        Request.HandleException(req, e, false);
        if (e is PhotoStorage.OversizeException)
        {
          return req.TextResponse("limit=" + this.storage.SizeLimit);
        } else if (e is PhotoService.SlotLimitException)
        {
          return req.TextResponse("limit=");
        } else if (e is PhotoStorage.InvalidImageException || e is CharacterService.NotAuthorizedException || e is CharacterService.NotFoundException || e is FormatException)
        {
          return req.FailureResponse();
        }
        else
        {
          // Do not turn storage, database, or image-decoding failures into
          // a misleading upload-size response. Preserve the original failure
          // so the server's request error boundary can report it accurately.
          throw;
        }
      }
      finally
      {
        this.uploadGate.Release();
      }
    }

    internal HttpResponse DeletePhoto(HttpRequest req)
    {
      try
      {
        var token = req.GetBearerToken();
        var id = Convert.ToUInt32(req.GetFormParameter("uid"));
        var slotIdentifier = req.GetFormParameter("slot");

        var character = this.characterService.FindAndAuthorize(token, id);
        var slot = this.photoService.GetPhoto(id, slotIdentifier);

        Log.Debug("Client {endpoint} deleting photo of {id} at {slot}", req.GetEndpoint(), id, slotIdentifier);
        var hashStillReferenced = this.photoService.DeletePhoto(token, character, slot);
        if (!hashStillReferenced)
        {
          this.storage.Delete(slot.Hash);
        }
        return req.TextResponse("ok");
      }
      catch (Exception e)
      {
        Request.HandleException(req, e);
        if (e is CharacterService.NotAuthorizedException || e is CharacterService.NotFoundException || e is Database.NotFoundException || e is FormatException)
        {
          return req.FailureResponse();
        }
        else
        {
          throw;
        }
      }
    }

    internal HttpResponse SetAvatar(HttpRequest req)
    {
      try
      {
        var token = req.GetBearerToken();
        var id = Convert.ToUInt32(req.GetFormParameter("uid"));
        var slot = req.GetFormParameter("slot");

        Log.Debug("Client {endpoint} setting avatar of {id} to {slot}", req.GetEndpoint(), id, slot);
        this.photoService.SetAvatar(token, id, slot);
        return req.TextResponse("ok");
      }
      catch (Exception e)
      {
        Request.HandleException(req, e);
        if (e is CharacterService.NotAuthorizedException || e is CharacterService.NotFoundException || e is Database.NotFoundException || e is FormatException)
        {
          return req.FailureResponse();
        }
        else
        {
          throw;
        }
      }
    }

  }
}
