using System;
using System.ServiceModel;
using System.ServiceModel.Description;

namespace Service
{
    class Program
    {
        static void Main(string[] args)
        {
            ServiceHost host = null;

            try
            {
                host = new ServiceHost(typeof(ConsumptionService));

                // Pretplate na događaje — logovanje na konzoli (Zadatak 8)
                // ServiceHost ne pruža direktan pristup instanci, zato koristimo
                // IInstanceProvider ili jednostavniji pristup: InstanceContextMode.Single
                // da bi mogli da se pretplatimo direktno na instancu.
                // Zato koristimo PerCall, ali logujemo kroz Console u samoj klasi.
                // Alternativno, koristimo Single mode:
                var instance = new ConsumptionService();

                // Pretplate na događaje
                instance.OnTransferStarted += (s, e) =>
                    Console.WriteLine($"[DOGAĐAJ] OnTransferStarted: " +
                        $"Zemlja={e.CountryCode}, Datum={e.Date}, " +
                        $"UkupnoUzoraka={e.TotalSamples}");

                instance.OnSampleReceived += (s, e) =>
                    Console.WriteLine($"[DOGAĐAJ] OnSampleReceived: " +
                        $"{e.Received}/{e.Total} ({e.PercentDone:F1}%)");

                instance.OnTransferCompleted += (s, e) =>
                    Console.WriteLine($"[DOGAĐAJ] OnTransferCompleted: " +
                        $"Zemlja={e.CountryCode}, PrimljenoUzoraka={e.TotalSamples}");

                instance.OnWarningRaised += (s, e) =>
                    Console.WriteLine($"[DOGAĐAJ] OnWarningRaised: " +
                        $"Tip={e.WarningType}, Hour={e.Hour}, " +
                        $"MeterID={e.MeterID}, Poruka={e.Message}");

                // Pokretanje hosta sa singleton instancom
                host = new ServiceHost(instance);
                host.Open();

                Console.WriteLine("Servis pokrenut na net.tcp://localhost:4000");
                Console.WriteLine("Pritisnite Enter za zaustavljanje...");
                Console.ReadLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Greška pri pokretanju servisa: " + ex.Message);
            }
            finally
            {
                // finally garantuje zatvaranje resursa (Zadatak 4)
                if (host != null && host.State == CommunicationState.Opened)
                {
                    try { host.Close(); }
                    catch { host.Abort(); }
                }
            }
        }
    }
}