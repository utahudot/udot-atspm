import '@testing-library/jest-dom'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLeaveWarning } from './useLeaveWarning'

const PAGE = '/admin/system-settings'
const OTHER_PAGE = '/admin/users'

type RouteChangeListener = (url: string) => void
type PopStateCallback = (state: {
  url: string
  as: string
  options: object
}) => boolean

const mockRouteChangeListeners = new Set<RouteChangeListener>()
let mockPopStateCallback: PopStateCallback | null = null
/** The addresses the router actually moved to. */
let mockVisited: string[] = []

/**
 * Starts a move to another address the way Next does: each routeChangeStart
 * listener hears it first, and one that throws stops it.
 */
const mockStartNavigation = (url: string) => {
  try {
    mockRouteChangeListeners.forEach((listener) => listener(url))
  } catch {
    return false
  }
  mockVisited.push(url)
  return true
}

const mockRouter = {
  asPath: PAGE,
  push: jest.fn((url: string) =>
    mockStartNavigation(url)
      ? Promise.resolve(true)
      : Promise.reject(new Error('Navigation stopped.'))
  ),
  back: jest.fn(),
  beforePopState: jest.fn((callback: PopStateCallback) => {
    mockPopStateCallback = callback
  }),
  events: {
    on: jest.fn((event: string, listener: RouteChangeListener) => {
      if (event === 'routeChangeStart') mockRouteChangeListeners.add(listener)
    }),
    off: jest.fn((event: string, listener: RouteChangeListener) => {
      if (event === 'routeChangeStart') {
        mockRouteChangeListeners.delete(listener)
      }
    }),
  },
}

jest.mock('next/router', () => ({ useRouter: () => mockRouter }))

/** A page that uses the warning, with or without unsaved changes. */
const Page = ({ hasUnsavedEdits }: { hasUnsavedEdits: boolean }) => (
  <>{useLeaveWarning(hasUnsavedEdits)}</>
)

/** Follows a link, as Next does on a click; true when the page was left. */
const followLink = (url: string) => {
  let isLeft = false
  act(() => {
    isLeft = mockStartNavigation(url)
  })
  return isLeft
}

/**
 * Presses Back or Forward to another address. Next asks its beforePopState
 * callback first and stays when it answers false; true when the page was left.
 */
const stepHistoryTo = (url: string) => {
  let isLeft = true
  act(() => {
    isLeft = mockPopStateCallback?.({ url, as: url, options: {} }) ?? true
  })
  return isLeft
}

/** Refreshes or closes the tab; true when the browser is asked to confirm first. */
const unloadPage = () => {
  const event = new Event('beforeunload', { cancelable: true })
  window.dispatchEvent(event)
  return event.defaultPrevented
}

const leaveDialog = () =>
  screen.queryByRole('dialog', { name: 'Unsaved Changes' })

const waitForLeaveDialogToClose = () =>
  waitFor(() => expect(leaveDialog()).not.toBeInTheDocument())

describe('useLeaveWarning', () => {
  beforeEach(() => {
    jest.clearAllMocks()
    mockRouteChangeListeners.clear()
    mockPopStateCallback = null
    mockVisited = []
  })

  describe('with unsaved changes', () => {
    it('holds a link to another page and asks first', () => {
      render(<Page hasUnsavedEdits />)

      expect(followLink(OTHER_PAGE)).toBe(false)

      expect(leaveDialog()).toBeInTheDocument()
      expect(
        screen.getByText('There are unsaved changes. Continue without saving?')
      ).toBeInTheDocument()
      expect(mockVisited).toEqual([])
    })

    it('goes to the link once the person proceeds, without asking again', async () => {
      const user = userEvent.setup()
      render(<Page hasUnsavedEdits />)
      followLink(OTHER_PAGE)

      await user.click(screen.getByRole('button', { name: 'Proceed' }))

      expect(mockRouter.push).toHaveBeenCalledWith(OTHER_PAGE)
      expect(mockVisited).toEqual([OTHER_PAGE])
      await waitForLeaveDialogToClose()
    })

    it('stays on the page when the person cancels, and asks again next time', async () => {
      const user = userEvent.setup()
      render(<Page hasUnsavedEdits />)
      followLink(OTHER_PAGE)

      await user.click(screen.getByRole('button', { name: 'Cancel' }))
      await waitForLeaveDialogToClose()

      expect(mockRouter.push).not.toHaveBeenCalled()
      expect(mockVisited).toEqual([])
      expect(followLink(OTHER_PAGE)).toBe(false)
      expect(leaveDialog()).toBeInTheDocument()
    })

    it('holds Back and Forward, puts this page back in the address bar, and asks first', () => {
      render(<Page hasUnsavedEdits />)

      expect(stepHistoryTo(OTHER_PAGE)).toBe(false)

      expect(leaveDialog()).toBeInTheDocument()
      expect(mockRouter.push).toHaveBeenCalledTimes(1)
      expect(mockRouter.push).toHaveBeenCalledWith(PAGE, undefined, {
        shallow: true,
        scroll: false,
      })
      expect(mockRouter.back).not.toHaveBeenCalled()
    })

    it('takes one step back in history once the person proceeds after Back or Forward', async () => {
      const user = userEvent.setup()
      render(<Page hasUnsavedEdits />)
      stepHistoryTo(OTHER_PAGE)

      await user.click(screen.getByRole('button', { name: 'Proceed' }))

      expect(mockRouter.back).toHaveBeenCalledTimes(1)
      expect(mockRouter.push).not.toHaveBeenCalledWith(OTHER_PAGE)
      // The step back lands on the other page, and isn't held again.
      expect(stepHistoryTo(OTHER_PAGE)).toBe(true)
      await waitForLeaveDialogToClose()
    })

    it('stays on the page when the person cancels after Back or Forward', async () => {
      const user = userEvent.setup()
      render(<Page hasUnsavedEdits />)
      stepHistoryTo(OTHER_PAGE)

      await user.click(screen.getByRole('button', { name: 'Cancel' }))
      await waitForLeaveDialogToClose()

      expect(mockRouter.back).not.toHaveBeenCalled()
      expect(mockRouter.push).not.toHaveBeenCalledWith(OTHER_PAGE)
    })

    it('lets the page change only its query or hash, such as the open category', () => {
      render(<Page hasUnsavedEdits />)

      expect(followLink(`${PAGE}?tab=watchdog-emails`)).toBe(true)
      expect(followLink(`${PAGE}#top`)).toBe(true)
      expect(stepHistoryTo(`${PAGE}?tab=watchdog-am-checks`)).toBe(true)

      expect(leaveDialog()).not.toBeInTheDocument()
    })

    it('asks the browser to confirm a refresh or closing the tab', () => {
      render(<Page hasUnsavedEdits />)

      expect(unloadPage()).toBe(true)
    })
  })

  describe('without unsaved changes', () => {
    it('lets every way of leaving through without asking', () => {
      render(<Page hasUnsavedEdits={false} />)

      expect(followLink(OTHER_PAGE)).toBe(true)
      expect(stepHistoryTo(OTHER_PAGE)).toBe(true)
      expect(unloadPage()).toBe(false)
      expect(leaveDialog()).not.toBeInTheDocument()
    })

    it('stops holding once the changes are saved', () => {
      const { rerender } = render(<Page hasUnsavedEdits />)

      rerender(<Page hasUnsavedEdits={false} />)

      expect(followLink(OTHER_PAGE)).toBe(true)
      expect(stepHistoryTo(OTHER_PAGE)).toBe(true)
      expect(unloadPage()).toBe(false)
      expect(leaveDialog()).not.toBeInTheDocument()
    })
  })
})
