import { AxiosError, AxiosHeaders } from 'axios'
import {
  downloadErrorReason,
  fileNameFromContentDisposition,
  nameDownloadedFile,
} from '.'

jest.mock('@/api/data', () => jest.requireActual('@/api/data/data-api.schemas'))
jest.mock('@/features/data/components/dataTypeSelector', () => ({}))

// The test browser cannot read file text, so the body is attached directly.
const bodyFile = (body: string) =>
  Object.assign(new Blob([body]), { text: async () => body })

const failedWith = (status: number, data: unknown = '') =>
  new AxiosError('Request failed', 'ERR_BAD_REQUEST', undefined, undefined, {
    status,
    statusText: '',
    data,
    headers: {},
    config: { headers: new AxiosHeaders() },
  })

describe('fileNameFromContentDisposition', () => {
  it('reads the plain file name the Data API sends', () => {
    expect(
      fileNameFromContentDisposition(
        'attachment; filename=IndianaEvent_5000_2026-04-15_2026-04-16.csv'
      )
    ).toBe('IndianaEvent_5000_2026-04-15_2026-04-16.csv')
  })

  it('reads a quoted file name', () => {
    expect(
      fileNameFromContentDisposition('attachment; filename="plan file.csv"')
    ).toBe('plan file.csv')
  })

  it('prefers the encoded file name', () => {
    expect(
      fileNameFromContentDisposition(
        "attachment; filename=plan.csv; filename*=UTF-8''plan%20file.csv"
      )
    ).toBe('plan file.csv')
  })

  it('returns nothing when there is no file name', () => {
    expect(fileNameFromContentDisposition('inline')).toBeNull()
    expect(fileNameFromContentDisposition(undefined)).toBeNull()
  })
})

describe('nameDownloadedFile', () => {
  it('names the download with the file name the Data API sends', () => {
    const file = nameDownloadedFile.call(
      {} as never,
      new Blob(['eventCode']),
      new AxiosHeaders({
        'content-disposition': 'attachment; filename=SignalTimingPlan_7115.csv',
      })
    )

    expect(file).toBeInstanceOf(File)
    expect((file as File).name).toBe('SignalTimingPlan_7115.csv')
  })

  it('leaves the download unnamed when the Data API sends no file name', () => {
    const blob = new Blob(['[]'])

    expect(nameDownloadedFile.call({} as never, blob, new AxiosHeaders())).toBe(
      blob
    )
  })
})

describe('downloadErrorReason', () => {
  it('shows the detail of the Data API problem response', async () => {
    const error = failedWith(
      400,
      bodyFile(
        JSON.stringify({
          title: 'Date range too large',
          detail: 'Date range cannot exceed 31 days.',
        })
      )
    )

    expect(await downloadErrorReason(error)).toBe(
      'Date range cannot exceed 31 days.'
    )
  })

  it('falls back to the problem title', async () => {
    const error = failedWith(
      404,
      bodyFile(JSON.stringify({ title: 'Location not found' }))
    )

    expect(await downloadErrorReason(error)).toBe('Location not found')
  })

  it('explains an expired sign-in and missing permission', async () => {
    expect(await downloadErrorReason(failedWith(401))).toBe(
      'Your sign-in has expired. Sign in again.'
    )
    expect(await downloadErrorReason(failedWith(403))).toBe(
      'You do not have permission to export data.'
    )
  })

  it('names the error when the Data API sends no reason', async () => {
    expect(
      await downloadErrorReason(failedWith(500, bodyFile('Server error')))
    ).toBe('The download failed (error 500).')
  })

  it('says when the Data API could not be reached', async () => {
    expect(await downloadErrorReason(new Error('Network Error'))).toBe(
      'The download could not reach the Data API.'
    )
  })
})
