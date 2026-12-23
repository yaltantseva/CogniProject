using System.Globalization;
using Cogni.Abstractions.Repositories;
using Cogni.Models;
using Minio;
using Minio.DataModel.Args;
using System.Reactive.Linq;

namespace Cogni.Database.Repositories
{
    public class ImageRepository : IImageRepository
    {
        private const string BUCKET_NAME = "cogni-media";

        private readonly IMinioClient _minioClient;
        private readonly string _publicUrl;

        public ImageRepository(
            IConfiguration config,
            IMinioClientFactory minioFactory)
        {
            _minioClient = minioFactory.CreateClient();

            _publicUrl = config["Minio:PublicUrl"]?.TrimEnd('/')
                ?? throw new InvalidOperationException(
                    "Не задан параметр конфигурации Minio:PublicUrl");
        }

        public async Task<(string Url, string Name)> UploadImage(IFormFile file)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("Файл не выбран или пуст");

            var extension = file.ContentType?.ToLowerInvariant() switch
            {
                "image/jpeg" => ".jpg",
                "image/png" => ".png",
                _ => throw new InvalidDataException(
                    "Поддерживаются только JPG и PNG")
            };

            var objName = $"{Guid.NewGuid():N}{extension}";

            using var stream = file.OpenReadStream();

            await _minioClient.PutObjectAsync(
                new PutObjectArgs()
                    .WithBucket(BUCKET_NAME)
                    .WithObject(objName)
                    .WithStreamData(stream)
                    .WithObjectSize(file.Length)
                    .WithContentType(file.ContentType)
            );

            var url = $"{_publicUrl}/{BUCKET_NAME}/{objName}";

            return (url, objName);
        }

        public async Task DeleteImage(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("ID файла не задан");

            await _minioClient.RemoveObjectAsync(
                new RemoveObjectArgs()
                    .WithBucket(BUCKET_NAME)
                    .WithObject(name)
            );
        }  
    public async Task<List<MinioObjectInfo>> GetAllObjects()
    {
        var objects = new List<MinioObjectInfo>();

        var args = new ListObjectsArgs()
            .WithBucket(BUCKET_NAME)
            .WithRecursive(true);

        await foreach (var item in _minioClient.ListObjectsEnumAsync(args))
        {
            objects.Add(new MinioObjectInfo
            {
                Name = item.Key,
                LastModified = DateTime.TryParse(
                item.LastModified,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var modifiedDate)
                    ? modifiedDate
                    : DateTime.MinValue,

            Size = checked((long)item.Size)
            });
        }

        return objects;
    }

    public async Task DeleteImages(IEnumerable<string> names)
    {
        var objectNames = names
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct()
            .ToList();

        if (objectNames.Count == 0)
            return;

        var args = new RemoveObjectsArgs()
            .WithBucket(BUCKET_NAME)
            .WithObjects(objectNames);

        var errors = await _minioClient.RemoveObjectsAsync(args);

        var errorMessages = errors
            .Select(error => $"{error.Key}: {error.Message}")
            .ToList();

        if (errorMessages.Count > 0)
        {
            throw new InvalidOperationException(
                $"Ошибка удаления объектов: {string.Join("; ", errorMessages)}");
        }
    }

    }
}
