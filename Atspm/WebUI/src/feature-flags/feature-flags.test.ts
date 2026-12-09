import type { NextApiRequest, NextApiResponse } from 'next'
import handler from '../pages/api/feature-flags'

const original = process.env.ENABLE_SPEED_MANAGEMENT_TOOL
afterAll(() => {
  if (original === undefined) delete process.env.ENABLE_SPEED_MANAGEMENT_TOOL
  else process.env.ENABLE_SPEED_MANAGEMENT_TOOL = original
})
it.each([undefined, 'false', 'TRUE', 'true'])(
  'speed management flag is explicitly true only: %s',
  (value) => {
    if (value === undefined) delete process.env.ENABLE_SPEED_MANAGEMENT_TOOL
    else process.env.ENABLE_SPEED_MANAGEMENT_TOOL = value
    const json = jest.fn()
    const status = jest.fn().mockReturnValue({ json })
    handler({} as NextApiRequest, { status } as unknown as NextApiResponse)
    expect(json).toHaveBeenCalledWith(
      expect.objectContaining({ speedManagementTool: value === 'true' })
    )
  }
)
