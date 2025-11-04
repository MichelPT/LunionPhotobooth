using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PhotoboothApp.Models
{
    public class DownloadResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
        public List<string> DownloadedFiles { get; set; } = new();
        public List<string> FailedFiles { get; set; } = new();
    }
}
