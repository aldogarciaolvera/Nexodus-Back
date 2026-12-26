using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using Moq;
using Nexodus_Back.Infrastructure.Configuration;
using Nexodus_Back.Infrastructure.Services;

namespace Nexodus_Back.Tests;

[Trait("Category", "StorageR2")]
public class S3StorageServiceTests
{
    [Fact]
    public void CreateClientConfig_WithCloudflareR2Endpoint_ConfiguresRegionChecksumsAndPathStyle()
    {
        // Arrange
        var options = new S3Options
        {
            AccessKey = "r2-access",
            SecretKey = "r2-secret",
            ServiceUrl = "  1234567890abcdef.r2.cloudflarestorage.com/ ",
            BucketName = "nexodus",
            Region = "auto"
        };

        // Act
        var config = S3StorageService.CreateClientConfig(options);

        // Assert (AWS SDK ClientConfig.ServiceURL normalizes base URLs with a trailing slash)
        Assert.Equal("https://1234567890abcdef.r2.cloudflarestorage.com/", config.ServiceURL);
        Assert.True(config.ForcePathStyle);
        Assert.Equal("auto", config.AuthenticationRegion);
        Assert.Equal(RequestChecksumCalculation.WHEN_REQUIRED, config.RequestChecksumCalculation);
        Assert.Equal(ResponseChecksumValidation.WHEN_REQUIRED, config.ResponseChecksumValidation);
    }

    [Fact]
    public async Task GetFileUrlAsync_WhenPublicUrlConfigured_ReturnsNormalizedPublicUrlWithoutSigning()
    {
        // Arrange
        var s3Client = new Mock<IAmazonS3>(MockBehavior.Strict);
        var options = Options.Create(new S3Options
        {
            AccessKey = "r2-access",
            SecretKey = "r2-secret",
            ServiceUrl = "https://1234567890abcdef.r2.cloudflarestorage.com",
            BucketName = "nexodus",
            Region = "auto",
            PublicUrl = "https://cdn.nexodus.app/"
        });

        var service = new S3StorageService(s3Client.Object, options);

        // Act
        var url = await service.GetFileUrlAsync(@"\stretching\0001.thumb.webp");

        // Assert
        Assert.Equal("https://cdn.nexodus.app/stretching/0001.thumb.webp", url);
        s3Client.Verify(c => c.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()), Times.Never);
    }

    [Fact]
    public async Task GetFileUrlAsync_WithoutPublicUrl_SignsHttpsGetUrlForR2Bucket()
    {
        // Arrange
        var s3Client = new Mock<IAmazonS3>();
        GetPreSignedUrlRequest? captured = null;
        s3Client.Setup(c => c.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback<GetPreSignedUrlRequest>(r => captured = r)
            .Returns("https://signed.r2.example/nexodus/0001.gif");

        var options = Options.Create(new S3Options
        {
            AccessKey = "r2-access",
            SecretKey = "r2-secret",
            ServiceUrl = "https://1234567890abcdef.r2.cloudflarestorage.com",
            BucketName = "nexodus",
            Region = "auto"
        });

        var service = new S3StorageService(s3Client.Object, options);

        // Act
        var url = await service.GetFileUrlAsync("/0001.gif");

        // Assert
        Assert.Equal("https://signed.r2.example/nexodus/0001.gif", url);
        Assert.NotNull(captured);
        Assert.Equal("nexodus", captured!.BucketName);
        Assert.Equal("0001.gif", captured.Key);
        Assert.Equal(HttpVerb.GET, captured.Verb);
        Assert.Equal(Protocol.HTTPS, captured.Protocol);
    }

    [Fact]
    public async Task GetFileUrlAsync_WithTraversalKey_ReturnsEmptyString()
    {
        var service = new S3StorageService(
            Mock.Of<IAmazonS3>(),
            Options.Create(new S3Options
            {
                AccessKey = "a",
                SecretKey = "b",
                ServiceUrl = "https://1234567890abcdef.r2.cloudflarestorage.com",
                BucketName = "nexodus"
            }));

        var url = await service.GetFileUrlAsync("../secret.txt");

        Assert.Equal(string.Empty, url);
    }
}
