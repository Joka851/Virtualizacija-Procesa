using Common;
using System;
using System.Collections.Generic;
using System.IO;

namespace Client
{
    public class CsvParser : IDisposable
    {
        private bool disposed = false;
        private StreamReader reader;
        private StreamWriter rejectsWriter;
        private readonly string filePath;
        private readonly string countryCode;
        private readonly string targetDate;

        public CsvParser(string filePath, string countryCode, string targetDate)
        {
            this.filePath = filePath;
            this.countryCode = countryCode;
            this.targetDate = targetDate;

            rejectsWriter = new StreamWriter("rejected_client.csv", append: false);
            rejectsWriter.WriteLine("RowIndex,OriginalRow,Reason");
            rejectsWriter.Flush();
        }

        public List<HourlyConsumptionSample> Parse()
        {
            List<HourlyConsumptionSample> samples =
                new List<HourlyConsumptionSample>();

            reader = new StreamReader(filePath);

            // Čitanje zaglavlja
            string header = reader.ReadLine();
            if (header == null)
            {
                Console.WriteLine("Fajl je prazan!");
                return samples;
            }

            // Pronalaženje indeksa kolona
            string[] columns = header.Split(',');
            int utcIndex = FindColumnIndex(columns, "utc_timestamp");
            int localIndex = FindColumnIndex(columns, "cet_cest_timestamp");
            int actualIndex = FindColumnIndex(columns,
                              $"{countryCode}_load_actual_entsoe_transparency");
            int forecastIndex = FindColumnIndex(columns,
                                $"{countryCode}_load_forecast_entsoe_transparency");

            // Provjera da li postoje obje kolone za izabranu zemlju
            if (actualIndex == -1 || forecastIndex == -1)
            {
                Console.WriteLine($"Greška konfiguracije: Ne postoje kolone " +
                                  $"za zemlju {countryCode}!");
                return samples;
            }

            string line;
            int rowIndex = 1;

            while ((line = reader.ReadLine()) != null)
            {
                rowIndex++;
                string[] fields = line.Split(',');

                try
                {
                    // Provjera da li red pripada targetDate
                    string utcTimestamp = fields[utcIndex].Trim();
                    if (!utcTimestamp.StartsWith(targetDate))
                    {
                        continue; // preskoči redove koji nisu za izabrani dan
                    }

                    string localTimestamp = fields[localIndex].Trim();

                    // Parsiranje sata iz timestamp-a
                    DateTime dt = DateTime.Parse(utcTimestamp);
                    int hour = dt.Hour;

                    // Parsiranje ActualMW
                    string actualStr = fields[actualIndex].Trim();
                    if (string.IsNullOrEmpty(actualStr) || actualStr == "NaN")
                    {
                        WriteReject(rowIndex, line, "ActualMW je missing/NaN");
                        continue;
                    }

                    // Parsiranje ForecastMW
                    string forecastStr = fields[forecastIndex].Trim();
                    if (string.IsNullOrEmpty(forecastStr) || forecastStr == "NaN")
                    {
                        WriteReject(rowIndex, line, "ForecastMW je missing/NaN");
                        continue;
                    }

                    double actualMW = double.Parse(actualStr,
                                     System.Globalization.CultureInfo.InvariantCulture);
                    double forecastMW = double.Parse(forecastStr,
                                       System.Globalization.CultureInfo.InvariantCulture);

                    samples.Add(new HourlyConsumptionSample
                    {
                        TimestampUtc = utcTimestamp,
                        TimestampLocal = localTimestamp,
                        Hour = hour,
                        ActualMW = actualMW,
                        ForecastMW = forecastMW,
                        CountryCode = countryCode,
                        RowIndex = rowIndex
                    });
                }
                catch (Exception ex)
                {
                    WriteReject(rowIndex, line, ex.Message);
                }
            }

            Console.WriteLine($"Parsirano uzoraka: {samples.Count}");
            return samples;
        }

        private int FindColumnIndex(string[] columns, string name)
        {
            for (int i = 0; i < columns.Length; i++)
                if (columns[i].Trim() == name)
                    return i;
            return -1;
        }

        private void WriteReject(int rowIndex, string line, string reason)
        {
            rejectsWriter.WriteLine($"{rowIndex},{line},{reason}");
            rejectsWriter.Flush();
            Console.WriteLine($"Odbačen red {rowIndex}: {reason}");
        }

        // Dispose pattern
        ~CsvParser()
        {
            Dispose(false);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposed)
            {
                if (disposing)
                {
                    reader?.Dispose();
                    rejectsWriter?.Flush();
                    rejectsWriter?.Dispose();
                }
                disposed = true;
            }
        }
    }
}
