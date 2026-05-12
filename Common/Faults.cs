using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.Serialization;

namespace Common
{
    [DataContract]
    public class DataFormatFault
    {
        [DataMember]
        public string Message { get; set; }

        [DataMember]
        public string OriginalRow { get; set; }

        public DataFormatFault(string message, string originalRow)
        {
            Message = message;
            OriginalRow = originalRow;
        }
    }

    [DataContract]
    public class ValidationFault
    {
        [DataMember]
        public string Message { get; set; }

        [DataMember]
        public int RowIndex { get; set; }

        public ValidationFault(string message, int rowIndex)
        {
            Message = message;
            RowIndex = rowIndex;
        }
    }
}
