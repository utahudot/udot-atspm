import type { SystemSettingDto } from '@/api/config'
import CategoryRail, {
  Category,
} from '@/features/systemSettings/components/CategoryRail'
import ConfirmSaveDialog from '@/features/systemSettings/components/ConfirmSaveDialog'
import SaveBar from '@/features/systemSettings/components/SaveBar'
import SystemSettingRow, {
  rowIdFor,
  SETTINGS_PANEL_CONTAINER,
  SystemSettingWindowRow,
} from '@/features/systemSettings/components/SystemSettingRow'
import { useLeaveWarning } from '@/features/systemSettings/hooks/useLeaveWarning'
import { useOverrideEdits } from '@/features/systemSettings/hooks/useOverrideEdits'
import {
  describeSaveFailure,
  OVERRIDES_APPLY_NOTE,
} from '@/features/systemSettings/utils/saveMessage'
import {
  compareSections,
  getBlockingError,
  getShownError,
  groupSettingRows,
  itemRows,
  SettingGroupItem,
} from '@/features/systemSettings/utils/settingGroups'
import { toSystemSetting } from '@/features/systemSettings/utils/settingInfo'
import {
  formatSectionLabel,
  getSettingLabel,
  groupBySection,
} from '@/features/systemSettings/utils/systemSettingUtils'
import { useNotificationStore } from '@/stores/notifications'
import {
  alpha,
  Box,
  Divider,
  Theme,
  Typography,
  useMediaQuery,
} from '@mui/material'
import { useRouter } from 'next/router'
import { Fragment, useEffect, useRef, useState } from 'react'

const slugify = (text: string) =>
  text
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-|-$/g, '')

/** The first field in a row, to move focus to when the page shows its error. */
const FIELD_SELECTOR =
  'input:not([type="hidden"]):not([aria-hidden="true"]), [role="combobox"]'

const BORDER = '1px solid'

type SystemSettingsWorkbenchProps = {
  settings: SystemSettingDto[]
}

/**
 * The settings that can be overridden, in a rail of categories beside the open
 * category. A setting uses its job's own configuration until it is overridden
 * here. Edits stay while moving between categories, and one Save at the foot
 * of the panel sends them all.
 */
const SystemSettingsWorkbench = ({
  settings,
}: SystemSettingsWorkbenchProps) => {
  const router = useRouter()
  const {
    toRow,
    isSaving,
    setDraft,
    revealError,
    revealErrors,
    override,
    removeOverride,
    changeWindowHour,
    cancel,
    save: saveEdits,
  } = useOverrideEdits()
  const [isConfirming, setIsConfirming] = useState(false)
  // A setting to scroll to once its category is open, and whether to move focus to its field.
  const [scrollTarget, setScrollTarget] = useState<{
    key: string
    focus: boolean
  } | null>(null)
  const { addNotification } = useNotificationStore()
  const panelRef = useRef<HTMLElement>(null)
  const panelTitleRef = useRef<HTMLHeadingElement>(null)
  // Below this width the rail sits above the panel instead of beside it.
  const isStacked = useMediaQuery((theme: Theme) =>
    theme.breakpoints.down('md')
  )

  const sections = groupBySection(
    // The specification lets a setting come without a key; one can't be saved, so it is left out.
    settings.filter(({ key }) => key).map(toSystemSetting)
  )
    .sort((a, b) => compareSections(a.section, b.section))
    .map(({ section, items }) => {
      const sectionLabel = formatSectionLabel(section)
      const categories: Category[] = groupSettingRows(
        section,
        items.map(toRow)
      ).map((group) => ({
        ...group,
        id: slugify(`${sectionLabel} ${group.title}`),
      }))
      return { section, sectionLabel, categories }
    })

  const categories = sections.flatMap((section) => section.categories)
  const requestedTab =
    typeof router.query.tab === 'string' ? router.query.tab : null
  // The first category opens when the address names none.
  const activeCategory =
    categories.find((category) => category.id === requestedTab) ?? categories[0]

  const allItems = categories.flatMap((category) => category.items)
  const dirtyItems = allItems.filter((item) =>
    itemRows(item).some((row) => row.isDirty)
  )
  const dirtyRows = dirtyItems.flatMap(itemRows).filter((row) => row.isDirty)
  const isDirty = dirtyRows.length > 0
  const leaveDialog = useLeaveWarning(isDirty)

  // Scrolls once the row is on the page, which may take opening its category first.
  useEffect(() => {
    if (!scrollTarget) return
    const row = document.getElementById(rowIdFor(scrollTarget.key))
    if (!row) return
    row.scrollIntoView({ behavior: 'smooth', block: 'center' })
    if (scrollTarget.focus) {
      // Keyboard and screen reader users land on the field with the error, or the Override button after a refused removal.
      const target =
        row.querySelector<HTMLElement>(FIELD_SELECTOR) ??
        row.querySelector<HTMLElement>('button')
      target?.focus({ preventScroll: true })
    }
    setScrollTarget(null)
  }, [scrollTarget, activeCategory?.id])

  const selectTab = (id: string) => {
    router.replace(
      { pathname: router.pathname, query: { ...router.query, tab: id } },
      undefined,
      { shallow: true }
    )
  }

  /**
   * Opens a category from the rail. With the rail above the panel, the panel
   * may be off the screen, so it scrolls into view and focus moves to its
   * title, where the next Tab carries on from.
   */
  const selectCategory = (id: string) => {
    selectTab(id)
    if (isStacked) {
      panelTitleRef.current?.focus({ preventScroll: true })
      panelRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' })
    }
  }

  /**
   * Opens the category holding an item, even if another was opened while
   * saving, then scrolls to the item and moves focus to its field.
   */
  const showItem = (item: SettingGroupItem) => {
    const category = categories.find((c) => c.items.includes(item))
    if (category) selectTab(category.id)
    setScrollTarget({ key: itemRows(item)[0].setting.key, focus: true })
  }

  /** Shows the first item that matches, in the open category if it has one. */
  const showFirst = (matches: (item: SettingGroupItem) => boolean) => {
    const target = activeCategory?.items.find(matches) ?? allItems.find(matches)
    if (target) showItem(target)
  }

  const notifyNotSaved = (message: string) =>
    addNotification({
      type: 'error',
      title: 'Error Saving System Settings',
      message,
    })

  const save = async () => {
    // The dialog can still be clicked while it fades out, so a second click on Save does nothing.
    if (!isConfirming) return
    setIsConfirming(false)
    const { savedKeys, refusedKeys, missingKeys } = await saveEdits(dirtyRows)
    if (refusedKeys.length === 0 && missingKeys.length === 0) {
      addNotification({ type: 'success', title: 'System Settings Saved' })
      return
    }
    const refused = new Set(refusedKeys)
    showFirst((item) =>
      itemRows(item).some((row) => refused.has(row.setting.key))
    )
    notifyNotSaved(
      describeSaveFailure({
        savedCount: savedKeys.length,
        refusedCount: refusedKeys.length,
        missingLabels: dirtyRows
          .filter((row) => missingKeys.includes(row.setting.key))
          .map((row) => getSettingLabel(row.setting)),
      })
    )
  }

  const handleSave = () => {
    const blocked = allItems.filter((item) => getBlockingError(item) !== null)
    if (blocked.length > 0) {
      // Pressing Save shows the errors that stop it, without touching settings overridden afterward.
      revealErrors(blocked.flatMap(itemRows).map(({ setting }) => setting.key))
      showFirst((item) => getBlockingError(item) !== null)
      notifyNotSaved('Fix the settings with errors, then save again.')
      return
    }
    setIsConfirming(true)
  }

  const renderItem = (item: SettingGroupItem) => {
    const actions = {
      disabled: isSaving,
      onOverride: override,
      onRemove: removeOverride,
    }
    return item.type === 'range' ? (
      <SystemSettingWindowRow
        {...actions}
        label={item.label}
        description={item.description}
        start={item.start}
        end={item.end}
        endsNextDay={item.endsNextDay}
        error={getShownError(item)}
        onChange={changeWindowHour(item.start, item.end)}
      />
    ) : (
      <SystemSettingRow
        {...actions}
        row={item.row}
        onChange={setDraft}
        onBlur={revealError}
      />
    )
  }

  if (categories.length === 0) {
    return (
      <Typography color="text.secondary">
        There are no system settings to override yet.
      </Typography>
    )
  }

  const ActiveIcon = activeCategory.icon

  return (
    <Box>
      <Typography color="text.secondary" sx={{ mb: 4 }}>
        {`Each setting uses its job's own configuration until you override it here. ${OVERRIDES_APPLY_NOTE}`}
      </Typography>
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: {
            xs: 'minmax(0, 1fr)',
            md: '220px minmax(0, 1fr)',
          },
          columnGap: 4,
          rowGap: 2,
          alignItems: 'start',
        }}
      >
        <CategoryRail
          sections={sections}
          activeCategoryId={activeCategory.id}
          onSelect={selectCategory}
        />

        <Box
          ref={panelRef}
          component="section"
          aria-labelledby="system-settings-category-title"
          sx={{
            minWidth: 0,
            // Leaves a little room above the panel when it is scrolled to.
            scrollMarginTop: 16,
            display: 'flex',
            flexDirection: 'column',
            border: BORDER,
            borderColor: 'divider',
            borderRadius: '8px',
            boxShadow: 1,
            bgcolor: 'background.paper',
            // Clip, not hidden, so the save bar can stay at the bottom of the window while the page scrolls.
            overflow: 'clip',
            // Rows stack by the panel's own width, whether or not the rail sits beside it.
            containerType: 'inline-size',
            containerName: SETTINGS_PANEL_CONTAINER,
          }}
        >
          {/* A light tint sets the header apart from the rows under it. */}
          <Box
            sx={(theme) => ({
              minHeight: 56,
              px: 2,
              py: 2,
              bgcolor: alpha(theme.palette.primary.main, 0.05),
              borderBottom: BORDER,
              borderColor: 'divider',
            })}
          >
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
              <ActiveIcon sx={{ fontSize: 22, color: 'primary.main' }} />
              <Typography
                id="system-settings-category-title"
                ref={panelTitleRef}
                tabIndex={-1}
                component="h2"
                sx={{ fontSize: '20px', fontWeight: 700 }}
              >
                {activeCategory.title}
              </Typography>
            </Box>
            <Typography
              variant="body2"
              color="text.secondary"
              sx={{ mt: 0.25 }}
            >
              {activeCategory.description}
            </Typography>
          </Box>

          {/* Rows carry their own padding, so the dividers between them reach both sides of the panel. */}
          <Box sx={{ flex: 1 }}>
            {activeCategory.items.map((item, index) => (
              <Fragment key={itemRows(item)[0].setting.key}>
                {index > 0 && <Divider />}
                {renderItem(item)}
              </Fragment>
            ))}
          </Box>

          {(isDirty || isSaving) && (
            <SaveBar
              changeCount={dirtyItems.length}
              isSaving={isSaving}
              onCancel={cancel}
              onSave={handleSave}
            />
          )}
        </Box>
      </Box>

      <ConfirmSaveDialog
        open={isConfirming}
        items={dirtyItems}
        onClose={() => setIsConfirming(false)}
        onSave={save}
      />
      {leaveDialog}
    </Box>
  )
}

export default SystemSettingsWorkbench
