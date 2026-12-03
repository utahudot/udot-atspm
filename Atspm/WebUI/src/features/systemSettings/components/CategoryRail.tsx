import { accentText } from '@/features/systemSettings/components/accentText'
import {
  getShownError,
  SettingGroup,
} from '@/features/systemSettings/utils/settingGroups'
import type { SvgIconComponent } from '@mui/icons-material'
import { alpha, Box, List, ListItemButton, Typography } from '@mui/material'

/** A group of settings, listed in the rail and opened beside it. */
export type Category = SettingGroup & {
  /** Names the category in the address, such as watchdog-am-checks. */
  id: string
}

/** A section of settings, such as Watchdog, with its categories. */
export type RailSection = {
  section: string
  sectionLabel: string
  categories: Category[]
}

/** One entry in the rail. */
const RailItem = ({
  icon: Icon,
  title,
  isSelected,
  hasErrors,
  onClick,
}: {
  icon: SvgIconComponent
  title: string
  isSelected: boolean
  hasErrors: boolean
  onClick: () => void
}) => (
  <ListItemButton
    selected={isSelected}
    aria-current={isSelected ? 'page' : undefined}
    onClick={onClick}
    sx={(theme) => ({
      gap: 1.5,
      px: 1.5,
      py: 1,
      borderRadius: '6px',
      '&.Mui-selected, &.Mui-selected:hover': {
        // The theme's blue is too dim to read on its own tint in dark mode.
        color:
          theme.palette.mode === 'dark'
            ? accentText(theme, 'primary')
            : 'primary.main',
        backgroundColor: alpha(theme.palette.primary.main, 0.1),
      },
    })}
  >
    <Icon sx={{ fontSize: 16 }} />
    <Typography noWrap sx={{ fontSize: '14px', fontWeight: 500 }}>
      {title}
    </Typography>
    {hasErrors && (
      <Box
        component="span"
        role="img"
        aria-label="Has errors"
        sx={{
          ml: 'auto',
          flexShrink: 0,
          width: 8,
          height: 8,
          borderRadius: '50%',
          bgcolor: 'error.main',
        }}
      />
    )}
  </ListItemButton>
)

type CategoryRailProps = {
  sections: RailSection[]
  activeCategoryId: string
  onSelect: (categoryId: string) => void
}

/** The list of categories, under a heading for each section. A red dot marks a category with errors. */
const CategoryRail = ({
  sections,
  activeCategoryId,
  onSelect,
}: CategoryRailProps) => (
  <Box
    component="nav"
    aria-label="Setting categories"
    sx={{ display: 'flex', flexDirection: 'column', gap: '10px' }}
  >
    {sections.map(({ section, sectionLabel, categories }) => {
      const headingId = `system-settings-section-${section}`
      return (
        <Box key={section}>
          <Typography
            id={headingId}
            component="h2"
            color="text.secondary"
            sx={{ fontSize: '12px', fontWeight: 700, px: 1, py: 0.5 }}
          >
            {sectionLabel}
          </Typography>
          <List
            component="div"
            role="group"
            aria-labelledby={headingId}
            disablePadding
            sx={{ display: 'flex', flexDirection: 'column', gap: '2px' }}
          >
            {categories.map((category) => (
              <RailItem
                key={category.id}
                icon={category.icon}
                title={category.title}
                isSelected={category.id === activeCategoryId}
                hasErrors={category.items.some(
                  (item) => getShownError(item) !== null
                )}
                onClick={() => onSelect(category.id)}
              />
            ))}
          </List>
        </Box>
      )
    })}
  </Box>
)

export default CategoryRail
