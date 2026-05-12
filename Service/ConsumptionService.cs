using Common;
using System;
using System.Configuration;
using System.IO;
using System.ServiceModel;

namespace Service
{
    public class ConsumptionService : IConsumptionService, IDisposable
    {
        private bool disposed = false;
        private StreamWriter sessionWriter;
        private StreamWriter rejectsWriter;
        private SessionMeta currentMeta;
        private string sessionPath;
        private string rejectsPath;

        public void StartSession(SessionMeta meta)
        {
            currentMeta = meta;

            // Kreiranje strukture direktorijuma
            string basePath = ConfigurationManager.AppSettings["path"];
            string dirPath = Path.Combine(basePath, meta.CountryCode, meta.Date);

            if (!Directory.Exists(dirPath))
                Directory.CreateDirectory(dirPath);

            sessionPath = Path.Combine(dirPath, "session.csv");
            rejectsPath = Path.Combine(dirPath, "rejects.csv");

            // Otvaranje writera za session.csv
            sessionWriter = new StreamWriter(sessionPath, append: true);
            sessionWriter.WriteLine("TimestampUtc,TimestampLocal,Hour," +
                                    "ActualMW,ForecastMW,CountryCode,RowIndex");
            sessionWriter.Flush();

            // Otvaranje writera za rejects.csv
            rejectsWriter = new StreamWriter(rejectsPath, append: true);
            rejectsWriter.WriteLine("RowIndex,OriginalRow,Reason");
            rejectsWriter.Flush();

            Console.WriteLine($"Sesija started: {meta.CountryCode} | " +
                              $"{meta.Date} | Ukupno uzoraka: {meta.TotalSamples}");
        }

        public void PushSample(HourlyConsumptionSample sample)
        {
            try
            {
                // Validacija Hour
                if (sample.Hour < 0 || sample.Hour > 23)
                {
                    throw new FaultException<ValidationFault>(
                        new ValidationFault($"Neispravan sat: {sample.Hour}",
                                            sample.RowIndex));
                }

                // Validacija ActualMW
                if (sample.ActualMW < 0)
                {
                    throw new FaultException<ValidationFault>(
                        new ValidationFault($"ActualMW ne može biti negativan: " +
                                            $"{sample.ActualMW}", sample.RowIndex));
                }

                // Validacija ForecastMW
                if (sample.ForecastMW < 0)
                {
                    throw new FaultException<ValidationFault>(
                        new ValidationFault($"ForecastMW ne može biti negativan: " +
                                            $"{sample.ForecastMW}", sample.RowIndex));
                }

                // Upisivanje validnog reda u session.csv
                sessionWriter.WriteLine($"{sample.TimestampUtc}," +
                                        $"{sample.TimestampLocal}," +
                                        $"{sample.Hour}," +
                                        $"{sample.ActualMW}," +
                                        $"{sample.ForecastMW}," +
                                        $"{sample.CountryCode}," +
                                        $"{sample.RowIndex}");
                sessionWriter.Flush();

                Console.WriteLine($"Uzorak primljen — Hour: {sample.Hour} | " +
                                  $"Actual: {sample.ActualMW} MW | " +
                                  $"Forecast: {sample.ForecastMW} MW");
            }
            catch (FaultException)
            {
                throw; // propagiraj FaultException klijentu
            }
            catch (Exception ex)
            {
                throw new FaultException<DataFormatFault>(
                    new DataFormatFault(ex.Message, sample.RowIndex.ToString()));
            }
        }

        public void EndSession()
        {
            Console.WriteLine($"Sesija završena: {currentMeta?.CountryCode} | " +
                              $"{currentMeta?.Date}");
            Dispose();
        }

        // Dispose pattern
        ~ConsumptionService()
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
                    sessionWriter?.Flush();
                    sessionWriter?.Dispose();
                    rejectsWriter?.Flush();
                    rejectsWriter?.Dispose();
                }
                disposed = true;
            }
        }
    }
}