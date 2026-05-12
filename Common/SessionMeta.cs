using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.Serialization;

namespace Common
{
    [DataContract]
    public class SessionMeta
    {
        [DataMember]
        public string CountryCode { get; set; }

        [DataMember]
        public string Date { get; set; }  // format: "YYYY-MM-DD"

        [DataMember]
        public string SourceFileName { get; set; }

        [DataMember]
        public int TotalSamples { get; set; }
    }
}
