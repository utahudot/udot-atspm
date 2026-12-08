// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - index.ts
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//http://www.apache.org/licenses/LICENSE-2.
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// #endregion
import { Location } from '@/api/config'
import { GetEventLogDataFromLocationIdentifierAndDataTypeFormat } from '@/api/data'
import { DataTypeOption } from '@/features/data/components/dataTypeSelector'
import { dateToTimestamp } from '@/utils/dateTime'
import { AxiosHeaders, AxiosResponseTransformer, isAxiosError } from 'axios'

// The file formats the Data API can build exports in.
export type ResponseFormat =
  NonNullable<GetEventLogDataFromLocationIdentifierAndDataTypeFormat>

export const RESPONSE_FORMATS: ResponseFormat[] = Object.values(
  GetEventLogDataFromLocationIdentifierAndDataTypeFormat
)

export const generateFilename = (
  location: Location | null,
  selectedDataType: DataTypeOption | null,
  start: Date,
  end: Date,
  downloadFormat: ResponseFormat
): string => {
  const startStr = dateToTimestamp(start)
  const endStr = dateToTimestamp(end)
  const baseName = `${location?.locationIdentifier}_${selectedDataType?.name.replace(/\s+/g, '')}_${startStr}`

  return selectedDataType?.type === 'raw'
    ? `${baseName}.${downloadFormat}`
    : `${baseName}_${endStr}.${downloadFormat}`
}

// Reads the file name from a Content-Disposition header, preferring the encoded form.
export const fileNameFromContentDisposition = (
  header: unknown
): string | null => {
  if (typeof header !== 'string') return null

  const encoded = /filename\*\s*=\s*(?:[\w-]+'[^']*')?([^;]+)/i.exec(header)
  if (encoded) {
    try {
      return decodeURIComponent(encoded[1].trim().replace(/^"|"$/g, ''))
    } catch {
      // Fall back to the plain file name.
    }
  }

  const plain = /filename\s*=\s*(?:"([^"]*)"|([^;]+))/i.exec(header)
  const name = (plain?.[1] ?? plain?.[2])?.trim()
  return name || null
}

// Keeps the file name the Data API sends by returning the download as a named File.
export const nameDownloadedFile: AxiosResponseTransformer = (data, headers) => {
  const name = fileNameFromContentDisposition(
    AxiosHeaders.from(headers ?? {}).get('content-disposition')
  )
  return name && data instanceof Blob
    ? new File([data], name, { type: data.type })
    : data
}

const readProblemReason = async (data: unknown): Promise<string | null> => {
  try {
    const text = data instanceof Blob ? await data.text() : String(data)
    const problem = JSON.parse(text)
    return problem.detail || problem.title || null
  } catch {
    return null
  }
}

// The reason a download failed, from the Data API's problem response when it sends one.
export const downloadErrorReason = async (error: unknown): Promise<string> => {
  if (!isAxiosError(error) || !error.response) {
    return 'The download could not reach the Data API.'
  }

  const { status, data } = error.response
  if (status === 401) return 'Your sign-in has expired. Sign in again.'
  if (status === 403) return 'You do not have permission to export data.'

  return (
    (await readProblemReason(data)) ?? `The download failed (error ${status}).`
  )
}

export const downloadData = (file: Blob, filename: string) => {
  const url = URL.createObjectURL(file)
  const a = document.createElement('a')
  a.href = url
  a.download = filename
  document.body.appendChild(a)
  a.click()
  document.body.removeChild(a)
  URL.revokeObjectURL(url)
}
