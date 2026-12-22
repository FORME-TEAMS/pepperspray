using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.Utils;
using pepperspray.LoginServer;
using pepperspray.SharedServices;
using pepperspray.Resources;

namespace pepperspray.ChatServer.Protocol.Requests
{
  internal class Login : ARequest
  {
    private Configuration config = DI.Get<Configuration>();
    private CharacterService characterService = DI.Get<CharacterService>();
    private LoginService loginService = DI.Get<LoginService>();
    private LoginServerListener loginServer = DI.Get<LoginServerListener>();

    private string name, sex, token;
    private uint id;
    private Character character;
    private User user;

    internal static Login Parse(Message ev)
    {
      if (ev.data is Dictionary<string, object> == false)
      {
        return null;
      }

      var arguments = ev.data as Dictionary<string, object>;
      if (!arguments.TryGetValue("name", out var nameValue) || nameValue == null ||
        !arguments.TryGetValue("id", out var idValue) || idValue == null ||
        !arguments.TryGetValue("sex", out var sexValue) || sexValue == null ||
        !arguments.TryGetValue("token", out var tokenValue) || tokenValue == null)
      {
        return null;
      }

      var name = CharacterService.StripCharacterName(nameValue.ToString());
      if (string.IsNullOrWhiteSpace(name))
      {
        return null;
      }

      if (!uint.TryParse(idValue.ToString(), out var id))
      {
        return null;
      }

      var sex = sexValue.ToString();
      var token = tokenValue.ToString();
      if (string.IsNullOrWhiteSpace(sex) || string.IsNullOrWhiteSpace(token))
      {
        return null;
      }

      return new Login
      {
        name = name,
        id = id,
        sex = sex,
        token = token
      };
    }

    internal override bool Validate(PlayerHandle sender, ChatManager server)
    {
      ErrorException exception = null;
      try
      {
        this.user = this.loginService.AuthorizeUser(this.token);
        this.character = this.characterService.LoginCharacter(user, this.id, this.name, this.sex);

        PlayerHandle sameUserPlayer;
        lock (server)
        {
          sameUserPlayer = server.World.FindPlayerByUser(user);
        }

        if (sameUserPlayer != null)
        {
          server.KickPlayer(sameUserPlayer, Strings.LOGGED_IN_AS_ANOTHER_CHAR);
        }

        PlayerHandle sameNamePlayer;
        lock (server)
        {
          sameNamePlayer = server.World.FindPlayer(this.name);
        }

        if (sameNamePlayer != null)
        {
          server.KickPlayer(sameNamePlayer, Strings.LOGGED_IN_IN_ANOTHER_INSTANCE);
        }
      }
      catch (LoginService.InvalidTokenException)
      {
        exception = new ErrorException("invalid token", Strings.LOGIN_TOKEN_INVALID);
      }
      catch (CharacterService.NotAuthorizedException)
      {
        exception = new ErrorException("not authorized", Strings.NOT_AUTHORIZED_TO_PLAY_AS_THIS_CHARACTER);
      }
      catch (CharacterService.NotFoundException)
      {
        exception = new ErrorException("not found", Strings.CHARACTER_NOT_FOUND);
      }
      catch (ErrorException e)
      {
        exception = e;
      }
      catch (Exception e)
      {
        Log.Warning("Failed to login character {name} ({exceptionType}).", this.name, e.GetType().Name);
        exception = new ErrorException("internal", Strings.INTERNAL_SERVER_ERROR);
      }

      if (exception != null)
      {
        Log.Information("Kicking connection of {name}/{id} from {hash}/{address} ({reasonType}), terminating shortly after",
          this.name,
          this.id,
          sender.Stream.ConnectionHash,
          sender.Stream.ConnectionEndpoint,
          exception.GetType().Name);

        sender.Terminate(exception);
        return false;
      }
      else
      {
        return true;
      }
    }

    internal override IPromise<Nothing> Process(PlayerHandle sender, ChatManager server)
    {
      sender.Name = this.name;
      sender.Id = this.id;
      sender.Sex = this.sex;
      sender.Character = this.character;
      sender.User = this.user;
      sender.AdminOptions = new PlayerHandle.AdminOptionsConfiguration(this.user.AdminFlags);
      sender.Token = this.token;

      if (!sender.MarkLoggedIn())
      {
        this.characterService.CancelLogin(this.character);
        return Nothing.Resolved();
      }

      lock (server)
      {
        // The socket may close after MarkLoggedIn but before character
        // association. Recheck under the same lock used by PlayerLoggedOff
        // so a cancelled login cannot publish a stale token-to-character map.
        if (!sender.IsLoginActive())
        {
          this.characterService.CancelLogin(this.character);
          return Nothing.Resolved();
        }

        if (!this.loginServer.AssociateCharacter(this.token, this.character))
        {
          // The login-server socket may have disappeared or been replaced
          // while this chat login was being processed. Do not publish a
          // player whose authentication token no longer has a live client.
          this.characterService.CancelLogin(this.character);
          server.PlayerLoggedOff(sender);
          sender.Terminate(new ErrorException("terminated", "The login session is no longer available."));
          return Nothing.Resolved();
        }

        server.PlayerLoggedIn(sender);
      }

      return Nothing.Resolved();
    }
  }
}
