using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace OfdPipe.Core
{
    /// <summary>
    /// 一个输入文件的工作行。绑定进 <c>BindingList&lt;ConversionJob&gt;</c>。
    /// 所有被网格/详情读取的赋值都 raise PropertyChanged（UI 线程，见 ADR-0005）。
    /// </summary>
    public sealed class ConversionJob : INotifyPropertyChanged
    {
        private string _outputPath;
        private JobStatus _status;
        private int? _pageCount;
        private int? _elapsedMs;
        private int _warningCount;
        private string _message;
        private string _errorText;
        private IList<WarningGroup> _warningGroups;
        private IList<FontRecord> _fonts;
        private int? _processExitCode;
        private string _exitClass;

        public ConversionJob(Guid id, string sourceFullPath)
        {
            Id = id;
            SourcePath = sourceFullPath;
            Status = JobStatus.Pending;
            _warningGroups = new List<WarningGroup>();
            _fonts = new List<FontRecord>();
        }

        public Guid Id { get; }
        public string SourcePath { get; }
        public event PropertyChangedEventHandler PropertyChanged;

        public string OutputPath
        {
            get => _outputPath;
            set => SetField(ref _outputPath, value);
        }

        public JobStatus Status
        {
            get => _status;
            set => SetField(ref _status, value);
        }

        public int? PageCount
        {
            get => _pageCount;
            set => SetField(ref _pageCount, value);
        }

        public int? ElapsedMs
        {
            get => _elapsedMs;
            set => SetField(ref _elapsedMs, value);
        }

        public int WarningCount
        {
            get => _warningCount;
            set => SetField(ref _warningCount, value);
        }

        public string Message
        {
            get => _message;
            set => SetField(ref _message, value);
        }

        public string ErrorText
        {
            get => _errorText;
            set => SetField(ref _errorText, value);
        }

        public IList<WarningGroup> WarningGroups
        {
            get => _warningGroups;
            set => SetField(ref _warningGroups, value);
        }

        public IList<FontRecord> Fonts
        {
            get => _fonts;
            set => SetField(ref _fonts, value);
        }

        public int? ProcessExitCode
        {
            get => _processExitCode;
            set => SetField(ref _processExitCode, value);
        }

        public string ExitClass
        {
            get => _exitClass;
            set => SetField(ref _exitClass, value);
        }

        /// <summary>
        /// 清空结果字段（重试 / 进入 Running 前），保留 Id / SourcePath / OutputPath。
        /// 一次 PropertyChanged("")，避免连发 8 次网格刷新。
        /// </summary>
        public void ClearResultFields()
        {
            _warningCount = 0;
            _warningGroups = new List<WarningGroup>();
            _fonts = new List<FontRecord>();
            _errorText = null;
            _message = null;
            _pageCount = null;
            _elapsedMs = null;
            _exitClass = null;
            _processExitCode = null;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }

        private void SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
