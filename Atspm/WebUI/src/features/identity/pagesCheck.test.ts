import { renderHook } from '@testing-library/react'
import { PageNames, useGetAdminPagesList } from './pagesCheck'

const mockGetCookie = jest.fn()

jest.mock('js-cookie', () => ({
  __esModule: true,
  default: { get: (...args: unknown[]) => mockGetCookie(...args) },
}))

const adminPagesFor = (claims: string | undefined) => {
  mockGetCookie.mockImplementation((name: string) =>
    name === 'claims' ? claims : undefined
  )
  return renderHook(() => useGetAdminPagesList()).result.current
}

describe('useGetAdminPagesList', () => {
  beforeEach(() => {
    mockGetCookie.mockReset()
  })

  it('lists System Settings for an admin', () => {
    const pages = adminPagesFor('Admin')

    expect(pages.get(PageNames.SystemSettings)).toBe('/admin/system-settings')
  })

  it('lists System Settings when Admin is one of several claims', () => {
    const pages = adminPagesFor('User:View,Admin')

    expect(pages.get(PageNames.SystemSettings)).toBe('/admin/system-settings')
  })

  it('does not list System Settings for a user with only GeneralConfiguration:View', () => {
    const pages = adminPagesFor('GeneralConfiguration:View')

    expect(pages.has(PageNames.SystemSettings)).toBe(false)
    expect(pages.get(PageNames.FAQs)).toBe('/admin/faq')
  })

  it('does not list System Settings for any view permission', () => {
    const pages = adminPagesFor(
      [
        'GeneralConfiguration:View',
        'LocationConfiguration:View',
        'Device:View',
        'User:View',
        'Role:View',
        'SpeedConfiguration:View',
      ].join(',')
    )

    expect(pages.has(PageNames.SystemSettings)).toBe(false)
    expect(pages.size).toBeGreaterThan(0)
  })

  it('lists no pages without claims', () => {
    expect(adminPagesFor(undefined).size).toBe(0)
  })
})
