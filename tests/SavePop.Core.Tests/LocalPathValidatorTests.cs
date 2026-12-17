using SavePop.Core.Services;

namespace SavePop.Core.Tests;

public class LocalPathValidatorTests
{
    [Theory]
    [InlineData(@"C:\Users\Test\报告 2026.docx", @"C:\Users\Test", true)]
    [InlineData(@"E:\项目 资料\中文 目录\file.xlsx", @"E:\项目 资料\中文 目录", true)]
    [InlineData(@"\\fileserver\share\docs\demo.pptx", @"\\fileserver\share\docs", true)]
    [InlineData("Document1", "", false)]
    [InlineData("文档1.docx", "", false)]
    [InlineData("https://d.docs.live.net/12345/demo.docx", "https://d.docs.live.net/12345", false)]
    [InlineData("http://intranet/docs/a.docx", "http://intranet/docs", false)]
    [InlineData("file:///C:/test/a.docx", "file:///C:/test", false)]
    [InlineData("", "", false)]
    public void IsValidLocalFilePath_ValidatesCorrectly(string fullName, string directoryPath, bool expected)
    {
        bool actual = LocalPathValidator.IsValidLocalFilePath(fullName, directoryPath);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void CheckFileReadable_ReturnsReadableForExistingChinesePath()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"SavePop_Unit_{Guid.NewGuid():N}", "中文 目录");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "测试 样本.txt");

        try
        {
            File.WriteAllText(file, "hello savepop");
            LocalFileCheckResult check = LocalPathValidator.CheckFileReadable(file);

            Assert.True(check.IsReadable);
            Assert.Equal(LocalFileCheckStatus.Readable, check.Status);
            Assert.True(check.FileLength > 0);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(dir)!, true);
        }
    }

    [Fact]
    public void CheckFileReadable_ReturnsNotFoundForMissingFile()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"SavePop_Missing_{Guid.NewGuid():N}.docx");
        LocalFileCheckResult check = LocalPathValidator.CheckFileReadable(missing);
        Assert.Equal(LocalFileCheckStatus.NotFound, check.Status);
    }
}
