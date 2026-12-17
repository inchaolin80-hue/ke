using System;
using System.Collections.Generic;

namespace Keban
{
    public class CourseNode
    {
        public int id { get; set; }
        public string key { get; set; }
        public string name { get; set; }
        public string url { get; set; }
        public string status { get; set; }
        public string note { get; set; }
        public int totalSections { get; set; }
        public List<ChapterGroup> chapters { get; set; }
        public List<TaskItem> standaloneWorks { get; set; }

        public CourseNode()
        {
            status = "等待检查";
            note = "";
            chapters = new List<ChapterGroup>();
            standaloneWorks = new List<TaskItem>();
        }
    }

    public class ChapterGroup
    {
        public string title { get; set; }
        public List<LessonNode> lessons { get; set; }

        public ChapterGroup()
        {
            title = "默认章节";
            lessons = new List<LessonNode>();
        }
    }

    public class LessonNode
    {
        public string key { get; set; }
        public string name { get; set; }
        public string chapterTitle { get; set; }
        public string url { get; set; }
        public int pendingCount { get; set; }
        public string status { get; set; }
        public List<TaskItem> tasks { get; set; }

        public LessonNode()
        {
            status = "";
            tasks = new List<TaskItem>();
        }
    }

    public class TaskItem
    {
        public int id { get; set; }
        public int courseId { get; set; }
        public string courseKey { get; set; }
        public string courseName { get; set; }
        public string chapterTitle { get; set; }
        public string lessonKey { get; set; }
        public string lessonName { get; set; }
        public string lessonUrl { get; set; }
        public int tab { get; set; }
        public int index { get; set; }
        public int slot { get; set; }
        public string videoKey { get; set; }
        // kind: video | work | survey | discussion | vote | document | other
        public string kind { get; set; }
        // state: video | work | review | done
        public string state { get; set; }
        public string name { get; set; }
        public string status { get; set; }
        public string date { get; set; }
        public string url { get; set; }
        public string preview { get; set; }

        public TaskItem()
        {
            kind = "other";
            state = "review";
            name = "";
            status = "";
            date = "";
            url = "";
            preview = "";
            videoKey = "";
            chapterTitle = "";
            lessonKey = "";
            lessonName = "";
            lessonUrl = "";
        }
    }

    public class AppConfig
    {
        public bool autoPlay { get; set; }
        public bool autoWork { get; set; }
        public bool autoSubmitHomework { get; set; }
        public bool autoSubmit { get; set; }
        public bool autoVote { get; set; }
        public bool muted { get; set; }
        public double playbackRate { get; set; }
        public double rightZoom { get; set; }
        public string modelProvider { get; set; } // deepseek | ollama

        public AppConfig()
        {
            autoPlay = true;
            autoWork = true;
            autoSubmitHomework = true;
            autoSubmit = true;
            autoVote = true;
            muted = true;
            playbackRate = 0; // 0 = auto max
            rightZoom = 0.85; // fit Chaoxing video + sidebar cleanly
            modelProvider = "deepseek";
        }
    }

    public class SurveyQuestionDto
    {
        public string id { get; set; }
        public int number { get; set; }
        public string kind { get; set; } // single | multi | judge | blank | text
        public string question { get; set; }
        public List<SurveyOptionDto> options { get; set; }
        public int fields { get; set; }
        public bool filled { get; set; }
        public bool subjective { get; set; }

        public SurveyQuestionDto()
        {
            options = new List<SurveyOptionDto>();
        }
    }

    public class SurveyOptionDto
    {
        public string key { get; set; }
        public string text { get; set; }
    }
}
