using Abp.Dependency;
using Microsoft.AspNetCore.Hosting;
using System;
using System.IO;

namespace TOEIC.Exams
{
public class ExamImageStorage : IExamImageStorage, ITransientDependency
{
    private readonly IWebHostEnvironment _env;

    public ExamImageStorage(IWebHostEnvironment env)
    {
        _env = env;
    }

    public string Save(byte[] bytes, string extension)
    {
        var root = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
        var dir = Path.Combine(root, "exam-images");
        Directory.CreateDirectory(dir);
        var name = Guid.NewGuid().ToString("N") + extension;
        File.WriteAllBytes(Path.Combine(dir, name), bytes);
        return "/exam-images/" + name;
    }
}
}
