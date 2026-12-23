using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Protocol;
using pepperspray.ChatServer.Shell;
using pepperspray.ChatServer.Services;

namespace pepperspray.SharedServices
{
  internal interface IDIService
  {
    void Inject();
  }

  internal class DI
  {
    private static DI sync = new DI();
    private static Dictionary<Type, object> registeredServices = new Dictionary<Type, object>();

    internal static T Get<T>() where T: class, IDIService, new()
    {
      lock (DI.sync)
      {
        if (DI.registeredServices.TryGetValue(typeof(T), out var registered))
        {
          return (T)registered;
        }

        // Do not publish a partially injected service. If Inject throws,
        // a later request must be able to retry construction cleanly.
        var instance = new T();
        instance.Inject();
        DI.registeredServices.Add(typeof(T), instance);
        return instance;
      }
    }

    internal static void Register<T>(T service) where T : class, IDIService {
      if (service == null)
      {
        throw new ArgumentNullException(nameof(service));
      }

      lock (DI.sync)
      {
        // Injection must succeed before the new instance replaces the current
        // registration; failed replacement leaves the previous service intact.
        service.Inject();
        DI.registeredServices[typeof(T)] = service;
      }
    }
  }
}
