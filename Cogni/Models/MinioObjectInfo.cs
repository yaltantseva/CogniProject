
namespace Cogni.Models
{
    public class MinioObjectInfo
    {
        public string Name { get; set; } = string.Empty;
        public DateTime LastModified { get; set; }
        public long Size { get; set; }
    }
}
