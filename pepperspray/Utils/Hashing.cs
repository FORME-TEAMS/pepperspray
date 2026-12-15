using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace pepperspray.Utils
{
  internal class Hashing
  {
    internal static string Md5(string input)
    {
      using (var md5 = MD5.Create())
      {
        byte[] inputBytes = System.Text.Encoding.ASCII.GetBytes(input);
        byte[] hash = md5.ComputeHash(inputBytes);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < hash.Length; i++)
        {
          sb.Append(hash[i].ToString("x2"));
        }

        return sb.ToString();
      }
    }

    // Keep the legacy 32-character lowercase hexadecimal token format while
    // replacing predictable System.Random/MD5-derived session values with
    // 128 bits from the operating system's cryptographic random source.
    internal static string RandomToken()
    {
      var bytes = new byte[16];
      using (var generator = RandomNumberGenerator.Create())
      {
        generator.GetBytes(bytes);
      }

      var builder = new StringBuilder(bytes.Length * 2);
      for (int i = 0; i < bytes.Length; i++)
      {
        builder.Append(bytes[i].ToString("x2"));
      }

      return builder.ToString();
    }

    internal static string RandomDigits(int length)
    {
      if (length < 0)
      {
        throw new ArgumentOutOfRangeException(nameof(length));
      }

      var builder = new StringBuilder(length);
      var sample = new byte[1];

      using (var generator = RandomNumberGenerator.Create())
      {
        while (builder.Length < length)
        {
          generator.GetBytes(sample);

          // Reject the six values above 249 so each decimal digit has the
          // same probability instead of introducing modulo bias.
          if (sample[0] >= 250)
          {
            continue;
          }

          builder.Append((char)('0' + (sample[0] % 10)));
        }
      }

      return builder.ToString();
    }
  }
}
