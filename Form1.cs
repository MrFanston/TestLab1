using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace Laboratorn1
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private async void btnRun_Click(object sender, EventArgs e)
        {
            listView1.Items.Clear();

            string folder = AppDomain.CurrentDomain.BaseDirectory;
            var files = Directory.GetFiles(folder, "*.c");

            var groupStatusCount = new Dictionary<int, Dictionary<string, int>>();

            await Task.Run(() =>
            {
                foreach (var file in files)
                {
                    string fileName = Path.GetFileName(file);

                    var match = Regex.Match(fileName, @"^(\d+)_\d+\.c$");
                    if (!match.Success)
                        continue;

                    int group = int.Parse(match.Groups[1].Value);
                    string exe = Path.Combine(folder, Path.GetFileNameWithoutExtension(file) + ".exe");

                    var compileResult = RunProcess("gcc", $"\"{file}\" -o \"{exe}\"", 5000);

                    string status;

                    if (compileResult.ExitCode != 0)
                    {
                        status = "Compile error";
                    }
                    else
                    {
                        var runResult = RunProcess(exe, "", 5000);
                        if (runResult.ExitCode != 0)
                        {
                            status = "Runtime error";
                        }
                        else
                        {
                            string output = runResult.Output;
                            bool hasOk = output.Contains("Ok");
                            bool hasFalse = output.Contains("False");

                            if (hasOk && !hasFalse)
                                status = "Passed";
                            else if (!hasOk && hasFalse)
                                status = "Failed";
                            else if (hasOk && hasFalse)
                                status = "Mixed";
                            else
                                status = "Failed";
                        }
                    }

                    // Сохраняем данные для диаграммы
                    if (!groupStatusCount.ContainsKey(group))
                    {
                        groupStatusCount[group] = new Dictionary<string, int>
                {
                    { "Passed", 0 },
                    { "Failed", 0 },
                    { "Compile error", 0 },
                    { "Runtime error", 0 },
                    { "Mixed", 0 }
                };
                    }

                    groupStatusCount[group][status]++;

                    this.Invoke((Action)(() =>
                    {
                        listView1.Items.Add(new ListViewItem(new string[] { group.ToString(), fileName, status }));
                    }));
                }
            });

            // Обновление диаграмм после завершения всех файлов
            for (int g = 1; g <= 11; g++)
            {
                var chart = (Chart)this.tabControl1.TabPages[g - 1]
                    .Controls.OfType<Chart>()
                    .FirstOrDefault();
                if (chart == null) continue;

                chart.Series.Clear();
                chart.Legends.Clear();
                chart.Titles.Clear();

                chart.Legends.Add(new Legend
                {
                    Docking = Docking.Right,
                    Alignment = StringAlignment.Near,
                    LegendStyle = LegendStyle.Column,
                    Font = new Font("Segoe UI", 9, FontStyle.Regular)
                });

                var series = new Series
                {
                    ChartType = SeriesChartType.Pie,
                    IsValueShownAsLabel = true,
                    Label = "#PERCENT{P0}"   // подписи на секторах — проценты
                };

                if (groupStatusCount.ContainsKey(g))
                {
                    var data = groupStatusCount[g];
                    int total = data.Values.Sum();
                    chart.Titles.Add($"Группа {g} (Всего: {total})");

                    foreach (var kvp in data)
                    {
                        if (kvp.Value <= 0) continue;

                        int count = kvp.Value;
                        double percent = total > 0 ? (double)count / total * 100.0 : 0.0;

                        int idx = series.Points.AddXY(kvp.Key, count);   // возвращает индекс
                        var dp = series.Points[idx];                     // получаем DataPoint по индексу

                        dp.LegendText = $"{kvp.Key} ({count}, {percent:F1}%)";

                        // Цвета для наглядности
                        switch (kvp.Key)
                        {
                            case "Passed":
                                dp.Color = Color.Green;
                                break;
                            case "Failed":
                                dp.Color = Color.Red;
                                break;
                            case "Mixed":
                                dp.Color = Color.Goldenrod;
                                break;
                            case "Compile error":
                                dp.Color = Color.Gray;
                                break;
                            case "Runtime error":
                                dp.Color = Color.OrangeRed;
                                break;
                            default:
                                dp.Color = Color.LightGray;
                                break;
                        }
                    }
                }
                else
                {
                    chart.Titles.Add($"Группа {g} (Всего: 0)");
                }

                chart.Series.Add(series);
            }
        }





        private (int ExitCode, string Output) RunProcess(string fileName, string args, int timeoutMs = 5000)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = args,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using (var process = new Process { StartInfo = psi })
                {
                    process.Start();

                    string output = "";
                    process.OutputDataReceived += (s, e) => { if (e.Data != null) output += e.Data + "\n"; };
                    process.ErrorDataReceived += (s, e) => { if (e.Data != null) output += e.Data + "\n"; };
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    bool exited = process.WaitForExit(timeoutMs);
                    if (!exited)
                    {
                        process.Kill();
                        return (-1, "Runtime error: timeout");
                    }

                    process.WaitForExit();
                    return (process.ExitCode, output);
                }
            }
            catch (Exception ex)
            {
                return (-1, ex.Message);
            }
        }




    }
}
