using System.Net;
using System.Numerics;

namespace TestApp2
{
    class Program
    {
        static void Main(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string filePath = Path.Combine(baseDir, "geo-US.csv");

            if (!File.Exists(filePath))
            {
                Console.WriteLine($"файл базы данных не найден: {filePath}");
                Console.ReadLine();
                return;
            }

            Console.WriteLine("загрузка базы данных");
            var db = new GeoDatabase(filePath);
            Console.WriteLine($"загружено {db.RangeCount} диапазонов ip\n");

            while (true)
            {
                Console.WriteLine("введите ip-адрес ipv4 или ipv6 или exit для выхода");
                string input = Console.ReadLine()?.Trim();

                if (string.Equals(input, "exit", StringComparison.OrdinalIgnoreCase))
                    break;

                if (string.IsNullOrEmpty(input))
                    continue;

                var result = db.FindIpInfo(input);

                if (result != null)
                {
                    Console.WriteLine($"страна: {result.CountryName} ({result.CountryCode})");
                    Console.WriteLine($"штат: {result.StateName} ({result.StateCode})");
                }
                else
                {
                    Console.WriteLine("информация не найдена");
                }
                Console.WriteLine();
            }
        }
    }

    public class GeoDatabase
    {
        private readonly List<IpRange> _ranges = new();

        public int RangeCount => _ranges.Count;

        public GeoDatabase(string csvPath)
        {
            if (!File.Exists(csvPath))
                throw new FileNotFoundException($"файл не найден: {csvPath}");

            int lineCount = 0;
            foreach (var line in File.ReadLines(csvPath))
            {
                lineCount++;
                if (string.IsNullOrWhiteSpace(line)) continue;

                var parts = line.Split(',');
                if (parts.Length < 10) continue;

                string cidr = parts[0];
                string countryCode = parts[3];
                string countryName = parts[4];
                string stateCode = parts[5];
                string stateName = parts[6];

                if (TryParseCidr(cidr, out BigInteger start, out BigInteger end, out bool isV6))
                {
                    _ranges.Add(new IpRange
                    {
                        Start = start,
                        End = end,
                        IsIPv6 = isV6,
                        CountryCode = countryCode,
                        CountryName = countryName,
                        StateCode = stateCode,
                        StateName = stateName
                    });
                }
            }

            _ranges = _ranges.OrderBy(r => r.Start).ToList();
            Console.WriteLine($"обработано {lineCount} строк, создано {_ranges.Count} диапазонов");
        }

        public IpRange FindIpInfo(string ipString)
        {
            if (!IPAddress.TryParse(ipString, out var ip))
                return null;

            var isV6 = ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6;
            var ipNum = IpToBigInt(ip);

            int left = 0;
            int right = _ranges.Count - 1;

            while (left <= right)
            {
                int mid = (left + right) / 2;
                var range = _ranges[mid];

                if (range.IsIPv6 != isV6)
                {
                    if (isV6) left = mid + 1;
                    else right = mid - 1;
                    continue;
                }

                if (ipNum < range.Start)
                    right = mid - 1;
                else if (ipNum > range.End)
                    left = mid + 1;
                else
                    return range;
            }

            return null;
        }

        private static bool TryParseCidr(string cidr, out BigInteger start, out BigInteger end, out bool isV6)
        {
            start = end = 0;
            isV6 = false;

            var parts = cidr.Split('/');
            if (parts.Length != 2) return false;

            if (!IPAddress.TryParse(parts[0], out var ip)) return false;
            if (!int.TryParse(parts[1], out int prefix)) return false;

            isV6 = ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6;
            var ipBytes = ip.GetAddressBytes();
            int bitLength = ipBytes.Length * 8;

            if (prefix < 0 || prefix > bitLength) return false;

            BigInteger ipNum = IpToBigInt(ip);
            BigInteger mask = (BigInteger.One << (bitLength - prefix)) - 1;
            mask = ~mask;

            start = ipNum & mask;
            end = start + ((BigInteger.One << (bitLength - prefix)) - 1);
            return true;
        }

        private static BigInteger IpToBigInt(IPAddress ip)
        {
            var bytes = ip.GetAddressBytes();

            if (bytes.Length <= 8)
            {
                byte[] paddedBytes = new byte[16];
                Array.Copy(bytes, 0, paddedBytes, 16 - bytes.Length, bytes.Length);
                Array.Reverse(paddedBytes);
                return new BigInteger(paddedBytes);
            }
            else
            {
                Array.Reverse(bytes);
                return new BigInteger(bytes.Concat(new byte[] { 0 }).ToArray());
            }
        }
    }

    public class IpRange
    {
        public BigInteger Start { get; set; }
        public BigInteger End { get; set; }
        public bool IsIPv6 { get; set; }

        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string? StateCode { get; set; }
        public string? StateName { get; set; }
    }
}