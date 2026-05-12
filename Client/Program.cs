using Common;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.ServiceModel;

namespace Client
{
    class Program
    {
        static void Main(string[] args)
        {
            // Čitanje konfiguracije
            string countryCode = ConfigurationManager.AppSettings["CountryCode"];
            string targetDate = ConfigurationManager.AppSettings["Date"];
            string sourceFile = ConfigurationManager.AppSettings["SourceFileName"];

            Console.WriteLine($"Zemlja: {countryCode}");
            Console.WriteLine($"Datum: {targetDate}");
            Console.WriteLine($"Fajl: {sourceFile}");

            // Parsiranje CSV fajla
            List<HourlyConsumptionSample> samples;
            using (CsvParser parser = new CsvParser(sourceFile,
                                                    countryCode, targetDate))
            {
                samples = parser.Parse();
            }

            if (samples.Count == 0)
            {
                Console.WriteLine("Nema uzoraka za slanje.");
                Console.ReadLine();
                return;
            }

            // Povezivanje na servis
            ChannelFactory<IConsumptionService> factory = null;
            IConsumptionService proxy = null;

            try
            {
                factory = new ChannelFactory<IConsumptionService>(
                              "ConsumptionService");
                proxy = factory.CreateChannel();

                // StartSession
                SessionMeta meta = new SessionMeta
                {
                    CountryCode = countryCode,
                    Date = targetDate,
                    SourceFileName = sourceFile,
                    TotalSamples = samples.Count
                };
                proxy.StartSession(meta);

                // PushSample — slanje uzoraka jedan po jedan
                int poslato = 0;
                foreach (HourlyConsumptionSample sample in samples)
                {
                    try
                    {
                        proxy.PushSample(sample);
                        poslato++;

                        double procenat = (double)poslato / samples.Count * 100;
                        Console.WriteLine($"Prenos u toku... " +
                                          $"{poslato}/{samples.Count} " +
                                          $"({procenat:F1}%)");
                    }
                    catch (FaultException<ValidationFault> ex)
                    {
                        Console.WriteLine($"Validacija: {ex.Detail.Message}");
                    }
                    catch (FaultException<DataFormatFault> ex)
                    {
                        Console.WriteLine($"Format: {ex.Detail.Message}");
                    }
                }

                // EndSession
                proxy.EndSession();
                Console.WriteLine("Prenos završen!");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Greška: " + ex.Message);
            }
            finally
            {
                if (proxy != null)
                    ((IClientChannel)proxy).Close();
                if (factory != null)
                    factory.Close();
            }

            Console.ReadLine();
        }
    }
}

