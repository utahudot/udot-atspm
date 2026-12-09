#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.EventLogImporters/EventLogFileImporter.cs
// 
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
// http://www.apache.org/licenses/LICENSE-2.
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#endregion

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Runtime.CompilerServices;
using Utah.Udot.Atspm.Common;
using Utah.Udot.Atspm.Data.Models.EventLogModels;

namespace Utah.Udot.Atspm.Infrastructure.Services.EventLogImporters
{
    ///<inheritdoc cref="IEventLogImporter"/>
    public class EventLogFileImporter : ExecutableServiceWithProgressAsyncBase<Tuple<Device, FileInfo>, Tuple<Device, EventLogModelBase>, ControllerDecodeProgress>, IEventLogImporter
    {
        #region Fields

        private readonly IEnumerable<IEventLogDecoder> _decoders;
        protected readonly ILogger _log;
        protected readonly EventLogImporterConfiguration _options;

        #endregion

        ///<inheritdoc cref="IEventLogImporter"/>
        public EventLogFileImporter(IEnumerable<IEventLogDecoder> decoders, ILogger<IEventLogImporter> log, IOptionsSnapshot<EventLogImporterConfiguration> options) : base(true)
        {
            _decoders = decoders;
            _log = log;
            _options = options?.Get(GetType().Name) ?? options?.Value;
        }

        #region Properties

        #endregion

        #region Methods

        private bool IsAcceptableDateRange(EventLogModelBase log)
        {
            return log.Timestamp <= DateTime.Now && log.Timestamp > _options.EarliestAcceptableDate;
        }

        /// <inheritdoc/>
        public override bool CanExecute(Tuple<Device, FileInfo> parameter)
        {
            return parameter?.Item1?.DeviceConfiguration?.Decoders != null
                && parameter.Item2 != null
                && parameter.Item2.Exists;
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"></exception>
        /// <exception cref="FileNotFoundException"></exception>
        /// <exception cref="ExecuteException"></exception>
        public override async IAsyncEnumerable<Tuple<Device, EventLogModelBase>> Execute(Tuple<Device, FileInfo> parameter, IProgress<ControllerDecodeProgress> progress = null, [EnumeratorCancellation] CancellationToken cancelToken = default)
        {
            cancelToken.ThrowIfCancellationRequested();

            if (parameter == null)
                throw new ArgumentNullException(nameof(parameter), $"can not be null");

            var device = parameter.Item1;
            var file = parameter.Item2;

            if (device == null)
                throw new ArgumentNullException(nameof(device), $"can not be null");

            if (file == null)
                throw new ArgumentNullException(nameof(file), $"can not be null");

            if (!file.Exists)
                throw new FileNotFoundException($"File not found {file.FullName}", file.FullName);

            var decoders = device.DeviceConfiguration?.Decoders?.ToList();

            if (decoders == null)
                throw new ArgumentNullException(nameof(decoders), $"can not be null");

            if (!CanExecute(parameter))
                throw new ExecuteException();

            var logMessages = new EventLogDecoderLogMessages(_log, this.GetType().Name, device, file);
            var matchingDecoders = _decoders.Where(w => decoders.Contains(w.GetType().Name)).ToList();
            byte[] rawBytes = matchingDecoders.Count > 0
                ? await File.ReadAllBytesAsync(file.FullName, cancelToken)
                : [];

            foreach (IEventLogDecoder decoder in matchingDecoders)
            {
                cancelToken.ThrowIfCancellationRequested();

                List<EventLogModelBase> decodedLogs = new();

                using var rawStream = new MemoryStream(rawBytes, writable: false);
                Stream decompressedStream = null;

                try
                {
                    Stream decodeStream = rawStream;

                    if (decoder.IsCompressed(rawStream))
                    {
                        decompressedStream = decoder.Decompress(rawStream);
                        decodeStream = decompressedStream;
                    }

                    logMessages.DecodeLogFileMessage(file.FullName);

                    decodedLogs = decoder.Decode(device, decodeStream, cancelToken).ToList();
                }
                catch (EventLogDecoderException e)
                {
                    logMessages.DecodeLogFileException(file.FullName, e);
                }
                catch (OperationCanceledException e)
                {
                    logMessages.OperationCancelledException(file.FullName, e);
                    throw;
                }
                finally
                {
                    decompressedStream?.Dispose();
                }

                logMessages.DecodedLogsMessage(file.FullName, decodedLogs.Count);

                foreach (var log in decodedLogs)
                {
                    cancelToken.ThrowIfCancellationRequested();

                    if (IsAcceptableDateRange(log))
                    {
                        yield return Tuple.Create(device, log);
                    }
                }
            }

            logMessages.DeletingFileLogsMessage(file.FullName, _options.DeleteSource);

            if (_options.DeleteSource && file.Exists)
            {
                file.Delete();
            }
        }

        #endregion
    }
}
