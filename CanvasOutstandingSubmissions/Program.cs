using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using AppUtils;
using Tomlyn.Model;
using Tomlyn.Syntax;
using UVACanvasAccess.ApiParts;

namespace CanvasOutstandingSubmissions;

internal static class Program {
    public static async Task Main() {
        var home = new AppHome("canvas_outstanding_submissions");
            
        Console.WriteLine($"Using config path: {home.ConfigPath}");
            
        if (!home.ConfigPresent()) {
            Console.WriteLine("Need to generate a config file.");
                
            home.CreateConfig(new DocumentSyntax {
                Tables = {
                    new TableSyntax("tokens") {
                        Items = {
                            {"token", "PUT_TOKEN_HERE"}
                        }
                    },
                    new TableSyntax("parameters") {
                        Items = {
                            {"term_name_filter", new string[] { } },
                            {"cutoff_date", "2023-03-01"}
                        }
                    }
                }
            });

            Console.WriteLine("Created a new config file. Please go put in your token and input path.");
            return;
        }
            
        Console.WriteLine("Found config file.");
            
        var config = home.GetConfig();
        Debug.Assert(config != null, nameof(config) + " != null");
            
        var token = config.GetTable("tokens")
                          .Get<string>("token");

        var termNameFilter = config.GetTable("parameters")
                                   .Get<TomlArray>("term_name_filter")
                                   .Cast<string>()
                                   .ToArray();
            
        var cutoffDateStr = config.GetTable("parameters")
                                  .Get<string>("cutoff_date");
            
        var cutoffDateExists = DateTime.TryParse(cutoffDateStr, out var cutoffDate);

        if (cutoffDateExists) {
            Console.WriteLine($"Using cutoff date: {cutoffDateStr}");
        }

        var api = new Api(token, "https://uview.instructure.com/api/v1/");
            
        var totalOutstanding = 0;

        await foreach (var term in api.StreamEnrollmentTerms().Where(t => t.EndAt > DateTime.Today.AddDays(-21) 
                                                                          && t.SisTermId is not null 
                                                                          && !termNameFilter.Any(word => t.Name.ToLower().Contains(word)))) {
            await foreach (var course in api.StreamCourses(enrollmentTermId: term.Id)) {
                var courseOutstanding = 0;
                Console.WriteLine($"Processing course {course.Name} ({course.Id})");

                await foreach (var quiz in api.StreamCourseQuizzes(course.Id).Where(q => q.Id != null && (!cutoffDateExists || q.DueAt == null || q.DueAt > cutoffDate))) {
                    Debug.Assert(quiz.Id != null, "quiz.Id != null");
                    await foreach (var submission in api.StreamQuizSubmissions(course.Id, quiz.Id.Value)) {
                        if (submission.FinishedAt == null) {
                            totalOutstanding++;
                            courseOutstanding++;
                        }
                    }
                }
                    
                Console.WriteLine($"Course {course.Name} ({course.Id}) has {courseOutstanding} outstanding submissions.");
            }
        }

        Console.WriteLine($"Total outstanding submissions: {totalOutstanding}");
    }
}