import type { SystemSettingDto } from '@/api/config'
import type { OverrideChangeResult } from '@/features/systemSettings/types'
import { createTheme, ThemeProvider } from '@mui/material'
import '@testing-library/jest-dom'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import SystemSettingsWorkbench from './SystemSettingsWorkbench'

const mockMutateAsync = jest.fn()
const mockAddNotification = jest.fn()

jest.mock('@/features/systemSettings/api/systemSettings', () => ({
  useSaveSystemSettings: () => ({
    mutateAsync: (...args: unknown[]) => mockMutateAsync(...args),
    isLoading: false,
  }),
}))

jest.mock('@/stores/notifications', () => ({
  useNotificationStore: () => ({ addNotification: mockAddNotification }),
}))

/** Lets the page re-render when the address changes, as Next does. */
const mockAddressListeners = new Set<() => void>()

const mockRouter = {
  pathname: '/admin/system-settings',
  asPath: '/admin/system-settings',
  query: {} as Record<string, string>,
  replace: jest.fn(),
  push: jest.fn(),
  back: jest.fn(),
  beforePopState: jest.fn(),
  events: { on: jest.fn(), off: jest.fn() },
}

jest.mock('next/router', () => {
  const { useSyncExternalStore } =
    jest.requireActual<typeof import('react')>('react')
  const subscribe = (listener: () => void) => {
    mockAddressListeners.add(listener)
    return () => {
      mockAddressListeners.delete(listener)
    }
  }
  return {
    useRouter: () => {
      useSyncExternalStore(subscribe, () => mockRouter.query)
      return mockRouter
    },
  }
})

const WATCHDOG = 'WatchdogConfiguration'

const makeDto = (
  name: string,
  overrides: Partial<Omit<SystemSettingDto, 'key'>> = {}
): SystemSettingDto & { key: string } => ({
  key: `${WATCHDOG}:${name}`,
  section: WATCHDOG,
  name,
  value: null,
  description: null,
  valueType: 'String',
  isDefault: true,
  ...overrides,
})

const amStart = makeDto('AmStartHour', { valueType: 'Int32', value: '6' })
const amEnd = makeDto('AmEndHour', { valueType: 'Int32', value: '9' })
const minPhaseTerminations = makeDto('MinPhaseTerminations', {
  valueType: 'Int32',
  value: '1',
})
const percentThreshold = makeDto('PercentThreshold', {
  valueType: 'Double',
  value: '0.9',
})
const senderEmail = makeDto('DefaultEmailAddress', {
  value: 'watchdog@example.com',
  isDefault: false,
})

/** AM Checks, the first category, and Emails, with the sender address overridden. */
const SETTINGS = [
  amStart,
  amEnd,
  minPhaseTerminations,
  percentThreshold,
  senderEmail,
]

const MIN_PHASE_LABEL = 'Minimum Phase Terminations'
const PERCENT_LABEL = 'Max-Out and Force-Off Percent'
const SENDER_LABEL = 'Sender Email Address'
const CONFIRM_TITLE = 'Save these changes?'
const WHOLE_NUMBER_ERROR = 'Enter a whole number of 0 or more.'

const saved = (...keys: string[]): OverrideChangeResult[] =>
  keys.map((key) => ({ key, error: null, isMissing: false }))

const renderPage = (settings: SystemSettingDto[] = SETTINGS) => {
  const user = userEvent.setup()
  // The app gives the page a theme, which its layout reads.
  render(
    <ThemeProvider theme={createTheme()}>
      <SystemSettingsWorkbench settings={settings} />
    </ThemeProvider>
  )
  return user
}

type User = ReturnType<typeof renderPage>

const confirmDialog = () => screen.getByRole('dialog', { name: CONFIRM_TITLE })

const queryConfirmDialog = () =>
  screen.queryByRole('dialog', { name: CONFIRM_TITLE })

/** What the dialog says saving will do to a setting: the text beside its label. */
const listedChange = (label: string) =>
  within(confirmDialog()).getByText(label).nextElementSibling?.textContent

/** The panel showing the open category, named by its title. */
const categoryPanel = (title: string) =>
  screen.getByRole('region', { name: title })

const selectCategory = (user: User, title: string) =>
  user.click(screen.getByRole('button', { name: title }))

/** Overrides a setting and types a new value into its field. */
const overrideWith = async (user: User, label: string, value: string) => {
  await user.click(screen.getByRole('button', { name: `Override ${label}` }))
  const field = screen.getByRole('textbox', { name: label })
  await user.clear(field)
  await user.type(field, value)
  return field
}

/** Presses Save in the bar at the foot of the panel. */
const pressSave = (user: User) =>
  user.click(screen.getByRole('button', { name: 'Save' }))

const pressDialogButton = (user: User, name: 'Save' | 'Cancel') =>
  user.click(within(confirmDialog()).getByRole('button', { name }))

describe('SystemSettingsWorkbench', () => {
  beforeAll(() => {
    // jsdom has neither, and the page uses both.
    Object.defineProperty(window, 'matchMedia', {
      writable: true,
      value: (query: string) => ({
        matches: false,
        media: query,
        onchange: null,
        addListener: jest.fn(),
        removeListener: jest.fn(),
        addEventListener: jest.fn(),
        removeEventListener: jest.fn(),
        dispatchEvent: jest.fn(),
      }),
    })
    Element.prototype.scrollIntoView = jest.fn()
  })

  beforeEach(() => {
    jest.clearAllMocks()
    mockMutateAsync.mockReset()
    mockRouter.query = {}
    mockRouter.replace.mockImplementation(
      ({ query }: { query: Record<string, string> }) => {
        mockRouter.query = query
        mockAddressListeners.forEach((listener) => listener())
        return Promise.resolve(true)
      }
    )
  })

  it('leaves out a setting that comes without a key, since it could not be saved', () => {
    renderPage([
      amStart,
      amEnd,
      minPhaseTerminations,
      percentThreshold,
      { ...senderEmail, key: null },
    ])

    // Emails holds only that setting here, so the category isn't listed either.
    expect(
      screen.queryByRole('button', { name: 'Emails' })
    ).not.toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'AM Checks' })
    ).toBeInTheDocument()
  })

  describe('the dialog before every save', () => {
    it('asks before saving a single new value, and sends it only from the dialog', async () => {
      mockMutateAsync.mockResolvedValue(saved(minPhaseTerminations.key))
      const user = renderPage()
      await overrideWith(user, MIN_PHASE_LABEL, '3')
      expect(screen.getByText('1 unsaved change')).toBeInTheDocument()

      await pressSave(user)

      expect(confirmDialog()).toBeInTheDocument()
      expect(listedChange(MIN_PHASE_LABEL)).toBe('Override: 3')
      expect(mockMutateAsync).not.toHaveBeenCalled()

      await pressDialogButton(user, 'Save')

      expect(mockMutateAsync).toHaveBeenCalledTimes(1)
      expect(mockMutateAsync).toHaveBeenCalledWith([
        { key: minPhaseTerminations.key, value: '3' },
      ])
      await waitFor(() =>
        expect(mockAddNotification).toHaveBeenCalledWith({
          type: 'success',
          title: 'System Settings Saved',
        })
      )
      await waitFor(() => expect(queryConfirmDialog()).not.toBeInTheDocument())
      expect(screen.queryByText('1 unsaved change')).not.toBeInTheDocument()
    })

    it('asks before saving an override left at the value the server lists', async () => {
      const user = renderPage()
      await user.click(
        screen.getByRole('button', { name: `Override ${MIN_PHASE_LABEL}` })
      )

      await pressSave(user)

      expect(listedChange(MIN_PHASE_LABEL)).toBe('Override: 1')
      expect(mockMutateAsync).not.toHaveBeenCalled()
    })

    it('lists every change by its label with what saving will do, across categories', async () => {
      const user = renderPage()
      await user.click(
        screen.getByRole('button', { name: 'Override AM Window' })
      )
      await overrideWith(user, PERCENT_LABEL, '80')
      await selectCategory(user, 'Emails')
      await user.click(
        screen.getByRole('button', {
          name: `Remove override for ${SENDER_LABEL}`,
        })
      )
      expect(screen.getByText('3 unsaved changes')).toBeInTheDocument()

      await pressSave(user)

      expect(listedChange('AM Window')).toBe('Override: 6 AM – 9 AM')
      expect(listedChange(PERCENT_LABEL)).toBe('Override: 80%')
      expect(listedChange(SENDER_LABEL)).toBe('Remove override')
      expect(
        within(confirmDialog()).queryByText(MIN_PHASE_LABEL)
      ).not.toBeInTheDocument()
      expect(mockMutateAsync).not.toHaveBeenCalled()
    })

    it('sends nothing and keeps the edits when the dialog is cancelled', async () => {
      const user = renderPage()
      const field = await overrideWith(user, MIN_PHASE_LABEL, '3')
      await pressSave(user)

      await pressDialogButton(user, 'Cancel')

      await waitFor(() => expect(queryConfirmDialog()).not.toBeInTheDocument())
      expect(mockMutateAsync).not.toHaveBeenCalled()
      expect(screen.getByText('1 unsaved change')).toBeInTheDocument()
      expect(field).toHaveValue('3')
    })

    it('sends the changes once when Save in the dialog is clicked twice', async () => {
      let finishSave!: (results: OverrideChangeResult[]) => void
      mockMutateAsync.mockReturnValue(
        new Promise<OverrideChangeResult[]>((resolve) => {
          finishSave = resolve
        })
      )
      const user = renderPage()
      await overrideWith(user, MIN_PHASE_LABEL, '3')
      await pressSave(user)
      const dialogSave = within(confirmDialog()).getByRole('button', {
        name: 'Save',
      })

      await user.click(dialogSave)
      // The dialog is still fading out, so its Save can be clicked again.
      expect(dialogSave).toBeInTheDocument()
      await user.click(dialogSave)

      expect(mockMutateAsync).toHaveBeenCalledTimes(1)
      finishSave(saved(minPhaseTerminations.key))
      await waitFor(() => expect(mockAddNotification).toHaveBeenCalledTimes(1))
    })
  })

  describe('a blocked save', () => {
    it('stops on a whole number outside its range: no dialog, nothing sent, the error shown, and an error notification', async () => {
      const user = renderPage()
      const field = await overrideWith(user, MIN_PHASE_LABEL, '-5')

      await pressSave(user)

      expect(queryConfirmDialog()).not.toBeInTheDocument()
      expect(mockMutateAsync).not.toHaveBeenCalled()
      expect(screen.getByText(WHOLE_NUMBER_ERROR)).toBeVisible()
      expect(field).toHaveFocus()
      expect(mockAddNotification).toHaveBeenCalledTimes(1)
      expect(mockAddNotification).toHaveBeenCalledWith({
        type: 'error',
        title: 'Error Saving System Settings',
        message: 'Fix the settings with errors, then save again.',
      })
    })

    it('shows an error that was still waiting once Save is pressed', async () => {
      const user = renderPage([makeDto('DefaultEmailAddress', { value: '' })])
      await user.click(
        screen.getByRole('button', { name: `Override ${SENDER_LABEL}` })
      )
      expect(screen.queryByText('Enter a value.')).not.toBeInTheDocument()

      await pressSave(user)

      expect(screen.getByText('Enter a value.')).toBeVisible()
      expect(queryConfirmDialog()).not.toBeInTheDocument()
      expect(mockMutateAsync).not.toHaveBeenCalled()
    })

    it('opens the category holding the broken setting', async () => {
      const user = renderPage()
      await overrideWith(user, MIN_PHASE_LABEL, '-5')
      await selectCategory(user, 'Emails')
      expect(categoryPanel('Emails')).toBeInTheDocument()
      expect(screen.queryByText(WHOLE_NUMBER_ERROR)).not.toBeInTheDocument()

      await pressSave(user)

      expect(categoryPanel('AM Checks')).toBeInTheDocument()
      expect(screen.getByText(WHOLE_NUMBER_ERROR)).toBeVisible()
      expect(
        screen.getByRole('textbox', { name: MIN_PHASE_LABEL })
      ).toHaveFocus()
      expect(queryConfirmDialog()).not.toBeInTheDocument()
      expect(mockMutateAsync).not.toHaveBeenCalled()
    })
  })
})
