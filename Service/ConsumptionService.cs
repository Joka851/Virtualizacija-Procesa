using Common;
using System;
using System.Configuration;
using System.IO;
using System.ServiceModel;


namespace Service
{
    // ── Delegati i tipovi događaja ────────────────────────────────────────────
    public class TransferEventArgs : EventArgs
    {
        public string CountryCode { get; set; }
        public string Date { get; set; }
        public int TotalSamples { get; set; }
    }

    public class SampleEventArgs : EventArgs
    {
        public int Received { get; set; }
        public int Total { get; set; }
        public double PercentDone { get; set; }
    }

    public class WarningEventArgs : EventArgs
    {
        public string WarningType { get; set; }
        public int Hour { get; set; }
        public double ActualMW { get; set; }
        public double ForecastMW { get; set; }
        public string MeterID { get; set; }
        public string Message { get; set; }
    }

    // ──────────────────────────────────────────────────────────────────────────
    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single)]
    public class ConsumptionService : IConsumptionService, IDisposable
    {
        // ── Događaji (Zadatak 8) ──────────────────────────────────────────────
        public event EventHandler<TransferEventArgs> OnTransferStarted;
        public event EventHandler<SampleEventArgs> OnSampleReceived;
        public event EventHandler<TransferEventArgs> OnTransferCompleted;
        public event EventHandler<WarningEventArgs> OnWarningRaised;

        // ── Pragovi iz app.config ─────────────────────────────────────────────
        private readonly double underAlpha;
        private readonly double overBeta;
        private readonly double spikeDelta;
        private readonly double dailyLimit;

        // ── Stanje sesije ─────────────────────────────────────────────────────
        private bool disposed = false;
        private FileStream sessionStream;
        private StreamWriter sessionWriter;
        private FileStream rejectsStream;
        private StreamWriter rejectsWriter;
        private SessionMeta currentMeta;

        private int receivedCount = 0;
        private double dailySum = 0;
        private double? previousActual = null;  // za spike detekciju

        // ── Konstruktor ───────────────────────────────────────────────────────
        public ConsumptionService()
        {
            underAlpha = double.Parse(
                ConfigurationManager.AppSettings["UnderConsumptionAlpha"],
                System.Globalization.CultureInfo.InvariantCulture);
            overBeta = double.Parse(
                ConfigurationManager.AppSettings["OverConsumptionBeta"],
                System.Globalization.CultureInfo.InvariantCulture);
            spikeDelta = double.Parse(
                ConfigurationManager.AppSettings["SpikeDeltaMW"],
                System.Globalization.CultureInfo.InvariantCulture);
            dailyLimit = double.Parse(
                ConfigurationManager.AppSettings["DailyLimitMW"],
                System.Globalization.CultureInfo.InvariantCulture);
        }

        // ── Zadatak 6 + 8: StartSession ───────────────────────────────────────
        public void StartSession(SessionMeta meta)
        {
            currentMeta = meta;
            receivedCount = 0;
            dailySum = 0;
            previousActual = null;

            // Kreiranje strukture: Data/<CountryCode>/<YYYY-MM-DD>/
            string basePath = ConfigurationManager.AppSettings["path"];
            string dirPath = Path.Combine(basePath, meta.CountryCode, meta.Date);

            if (!Directory.Exists(dirPath))
                Directory.CreateDirectory(dirPath);

            string sessionPath = Path.Combine(dirPath, "session.csv");
            string rejectsPath = Path.Combine(dirPath, "rejects.csv");

            // FileStream + StreamWriter za session.csv (Zadatak 6 & 7)
            sessionStream = new FileStream(sessionPath, FileMode.Append,
                                           FileAccess.Write, FileShare.Read);
            sessionWriter = new StreamWriter(sessionStream);
            sessionWriter.WriteLine(
                "TimestampUtc,TimestampLocal,Hour,ActualMW,ForecastMW,CountryCode,RowIndex");
            sessionWriter.Flush();

            // FileStream + StreamWriter za rejects.csv
            rejectsStream = new FileStream(rejectsPath, FileMode.Append,
                                           FileAccess.Write, FileShare.Read);
            rejectsWriter = new StreamWriter(rejectsStream);
            rejectsWriter.WriteLine("RowIndex,OriginalRow,Reason");
            rejectsWriter.Flush();

            Console.WriteLine($"[SERVER] Sesija startovana: {meta.CountryCode} | " +
                              $"{meta.Date} | Ukupno uzoraka: {meta.TotalSamples}");

            // Događaj OnTransferStarted (Zadatak 8)
            OnTransferStarted?.Invoke(this, new TransferEventArgs
            {
                CountryCode = meta.CountryCode,
                Date = meta.Date,
                TotalSamples = meta.TotalSamples
            });
        }

        // ── Zadatak 7 + 8 + 9 + 10: PushSample ──────────────────────────────
        public void PushSample(HourlyConsumptionSample sample)
        {
            try
            {
                // Validacija Hour (Zadatak 3)
                if (sample.Hour < 0 || sample.Hour > 23)
                {
                    string reason = $"Neispravan sat: {sample.Hour}";
                    WriteReject(sample.RowIndex, sample.TimestampUtc, reason);
                    throw new FaultException<ValidationFault>(
                        new ValidationFault(reason, sample.RowIndex));
                }

                // Validacija ActualMW
                if (sample.ActualMW < 0)
                {
                    string reason = $"ActualMW negativan: {sample.ActualMW}";
                    WriteReject(sample.RowIndex, sample.TimestampUtc, reason);
                    throw new FaultException<ValidationFault>(
                        new ValidationFault(reason, sample.RowIndex));
                }

                // Validacija ForecastMW
                if (sample.ForecastMW < 0)
                {
                    string reason = $"ForecastMW negativan: {sample.ForecastMW}";
                    WriteReject(sample.RowIndex, sample.TimestampUtc, reason);
                    throw new FaultException<ValidationFault>(
                        new ValidationFault(reason, sample.RowIndex));
                }

                // Upisivanje validnog reda (Zadatak 6)
                sessionWriter.WriteLine(
                    $"{sample.TimestampUtc},{sample.TimestampLocal}," +
                    $"{sample.Hour},{sample.ActualMW},{sample.ForecastMW}," +
                    $"{sample.CountryCode},{sample.RowIndex}");
                sessionWriter.Flush();

                receivedCount++;

                // Zadatak 7 — status "prenos u toku"
                double pct = (double)receivedCount / currentMeta.TotalSamples * 100.0;
                Console.WriteLine(
                    $"[SERVER] Prenos u toku... {receivedCount}/{currentMeta.TotalSamples}" +
                    $" ({pct:F1}%) | Hour={sample.Hour} | " +
                    $"Actual={sample.ActualMW} MW | Forecast={sample.ForecastMW} MW");

                // Događaj OnSampleReceived (Zadatak 8)
                OnSampleReceived?.Invoke(this, new SampleEventArgs
                {
                    Received = receivedCount,
                    Total = currentMeta.TotalSamples,
                    PercentDone = pct
                });

                string meterID = $"{sample.CountryCode}-{sample.Hour:D2}";

                // ── Zadatak 9: Odstupanje od prognoze ─────────────────────────
                if (sample.ForecastMW > 0)
                {
                    if (sample.ActualMW < underAlpha * sample.ForecastMW)
                    {
                        RaiseWarning("UnderConsumptionWarning",
                            sample.Hour, sample.ActualMW, sample.ForecastMW, meterID,
                            $"Potrošnja ispod prognoze (alpha={underAlpha}): " +
                            $"Actual={sample.ActualMW} < {underAlpha}*Forecast={underAlpha * sample.ForecastMW:F1}");
                    }
                    else if (sample.ActualMW > overBeta * sample.ForecastMW)
                    {
                        RaiseWarning("OverConsumptionWarning",
                            sample.Hour, sample.ActualMW, sample.ForecastMW, meterID,
                            $"Prekoračenje prognoze (beta={overBeta}): " +
                            $"Actual={sample.ActualMW} > {overBeta}*Forecast={overBeta * sample.ForecastMW:F1}");
                    }
                }

                // ── Zadatak 10: Nagli skok ────────────────────────────────────
                if (previousActual.HasValue)
                {
                    double delta = sample.ActualMW - previousActual.Value;
                    if (Math.Abs(delta) > spikeDelta)
                    {
                        string direction = delta > 0 ? "RAST" : "PAD";
                        RaiseWarning("ConsumptionSpikeWarning",
                            sample.Hour, sample.ActualMW, sample.ForecastMW, meterID,
                            $"Nagli skok potrošnje ({direction}): " +
                            $"ΔActual={delta:F1} MW (prag={spikeDelta} MW)");
                    }
                }
                previousActual = sample.ActualMW;

                // ── Zadatak 10: Dnevni limit ──────────────────────────────────
                dailySum += sample.ActualMW;
                if (dailySum > dailyLimit)
                {
                    RaiseWarning("DailyLimitExceededWarning",
                        sample.Hour, sample.ActualMW, sample.ForecastMW, meterID,
                        $"Dnevni limit prekoračen: DailySum={dailySum:F1} MW > Limit={dailyLimit} MW");
                }
            }
            catch (FaultException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new FaultException<DataFormatFault>(
                    new DataFormatFault(ex.Message, sample.RowIndex.ToString()));
            }
        }

        // ── Zadatak 7 + 8: EndSession ─────────────────────────────────────────
        public void EndSession()
        {
            Console.WriteLine(
                $"[SERVER] Prenos završen! Primljeno uzoraka: {receivedCount}" +
                $" | Zemlja: {currentMeta?.CountryCode} | Datum: {currentMeta?.Date}");

            // Događaj OnTransferCompleted (Zadatak 8)
            OnTransferCompleted?.Invoke(this, new TransferEventArgs
            {
                CountryCode = currentMeta?.CountryCode,
                Date = currentMeta?.Date,
                TotalSamples = receivedCount
            });

            Dispose();
        }

        // ── Pomoćna metoda za upis odbačenih redova ───────────────────────────
        private void WriteReject(int rowIndex, string originalRow, string reason)
        {
            rejectsWriter?.WriteLine($"{rowIndex},{originalRow},{reason}");
            rejectsWriter?.Flush();
            Console.WriteLine($"[SERVER] Odbačen red {rowIndex}: {reason}");
        }

        // ── Pomoćna metoda za podizanje upozorenja ────────────────────────────
        private void RaiseWarning(string type, int hour, double actual,
                                   double forecast, string meterID, string msg)
        {
            Console.WriteLine($"[UPOZORENJE] {type} | Hour={hour} | " +
                              $"Actual={actual} MW | Forecast={forecast} MW | {msg}");

            OnWarningRaised?.Invoke(this, new WarningEventArgs
            {
                WarningType = type,
                Hour = hour,
                ActualMW = actual,
                ForecastMW = forecast,
                MeterID = meterID,
                Message = msg
            });
        }

        // ── Dispose pattern (Zadatak 4) ───────────────────────────────────────
        ~ConsumptionService() { Dispose(false); }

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
                    sessionStream?.Dispose();
                    rejectsWriter?.Flush();
                    rejectsWriter?.Dispose();
                    rejectsStream?.Dispose();
                }
                disposed = true;
            }
        }
    }
}