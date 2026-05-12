using System;
using System.ServiceModel;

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
                host.Open();
                Console.WriteLine("Servis pokrenut na net.tcp://localhost:4000");
                Console.WriteLine("Pritisnite Enter za zaustavljanje...");
                Console.ReadLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Greška: " + ex.Message);
            }
            finally
            {
                // Dispose pattern — finally garantuje zatvaranje
                if (host != null && host.State == CommunicationState.Opened)
                    host.Close();
            }
        }
    }
}
