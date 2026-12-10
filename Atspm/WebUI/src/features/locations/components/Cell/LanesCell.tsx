import { useCellNavigation } from '@/features/locations/components/Cell/CellNavigation'
import { hasLane, toggleLane } from '@/features/locations/utils/lanes'
import AddIcon from '@mui/icons-material/Add'
import { Box, TableCell, Tooltip, useTheme } from '@mui/material'
import { KeyboardEvent, useEffect, useRef, useState } from 'react'

interface LanesCellProps {
  approachId: number
  row: number
  col: number
  rowCount: number
  colCount: number
  value: string[] | null | undefined
  approachLanes: string[]
  onAddLane: () => void
  onUpdate: (lanes: string[]) => void
}

// Shows the approach's lanes as a strip, blue where this detector sits.
// Clicking a lane or pressing its number toggles it; "+" adds a lane to the
// approach. From the keyboard, Enter highlights the first lane, Left and Right
// move the highlight along the lanes and the "+", Space or Enter toggles the
// highlighted lane, Escape stops highlighting but keeps the cell selected, and
// Tab, Up or Down move to another cell.
export const LanesCell = ({
  approachId,
  row,
  col,
  rowCount,
  colCount,
  value,
  approachLanes,
  onAddLane,
  onUpdate,
}: LanesCellProps) => {
  const theme = useTheme()
  const {
    tabIndex,
    onFocus,
    onKeyDown: navKeyDown,
    isEditing,
    openEditor,
    closeEditor,
  } = useCellNavigation(approachId, row, col, rowCount, colCount)

  const cellRef = useRef<HTMLTableCellElement>(null)
  // The highlighted lane, or null for the "+". Kept as the lane rather than
  // its position, so adding a lane in front of it doesn't move it.
  const [cursorLane, setCursorLane] = useState<string | null>(null)
  const lanes = value ?? []
  const isFocused = tabIndex === 0
  // The "+" is the stop after the last lane
  const plusStop = approachLanes.length
  // Matched like any lane, so a named lane's spelling changing under it
  // ("left bay" to "Left Bay") doesn't lose it
  const cursorAt =
    cursorLane === null
      ? -1
      : approachLanes.findIndex((slot) => hasLane([slot], cursorLane))
  const highlighted = !isEditing ? null : cursorAt === -1 ? plusStop : cursorAt

  useEffect(() => {
    if (isFocused) cellRef.current?.focus()
  }, [isFocused])

  const handleKeyDown = (e: KeyboardEvent<HTMLElement>) => {
    // With a modifier, only moving between cells; anything else is left to
    // the browser, so it can't start lane editing away from lane 1
    if (e.ctrlKey || e.metaKey || e.altKey) {
      if (e.key === 'Tab' || e.key.startsWith('Arrow')) navKeyDown(e)
      return
    }
    const isAction =
      /^[1-9]$/.test(e.key) ||
      ['+', ' ', 'Enter', 'Backspace', 'Delete'].includes(e.key)
    if (e.repeat && isAction) {
      // A held key acts once, not over and over, including one held down
      // while Tab moved here from another cell
      e.preventDefault()
      return
    }
    if (/^[1-9]$/.test(e.key)) {
      e.preventDefault()
      // Only lanes on the strip; "+" is how a lane gets added
      if (approachLanes.includes(e.key)) {
        onUpdate(toggleLane(lanes, e.key))
      }
    } else if (e.key === 'Backspace' || e.key === 'Delete') {
      e.preventDefault()
      onUpdate([])
    } else if (e.key === '+') {
      e.preventDefault()
      onAddLane()
    } else if (highlighted === null && e.key === 'Enter') {
      e.preventDefault()
      setCursorLane(approachLanes[0] ?? null)
      openEditor()
    } else if (highlighted !== null && (e.key === 'Enter' || e.key === ' ')) {
      e.preventDefault()
      if (highlighted === plusStop) onAddLane()
      else onUpdate(toggleLane(lanes, approachLanes[highlighted]))
    } else if (
      highlighted !== null &&
      (e.key === 'ArrowLeft' || e.key === 'ArrowRight')
    ) {
      e.preventDefault()
      const step = e.key === 'ArrowLeft' ? -1 : 1
      const next = Math.max(0, Math.min(plusStop, highlighted + step))
      setCursorLane(approachLanes[next] ?? null)
    } else if (highlighted !== null && e.key === 'Escape') {
      e.preventDefault()
      closeEditor()
    } else if (e.key.length === 1) {
      // There is nothing to type into, so other keys do nothing here.
      e.preventDefault()
    } else {
      navKeyDown(e)
    }
  }

  // A dark ring just outside the lane, clear on both blue and grey lanes.
  // Raised so the next lane doesn't cover its right side.
  const highlightRing = {
    outline: `2px solid ${theme.palette.text.primary}`,
    outlineOffset: 1,
    position: 'relative',
    zIndex: 1,
  } as const
  const highlightSx = (stop: number) =>
    highlighted === stop ? highlightRing : {}

  return (
    <TableCell
      ref={cellRef}
      role="gridcell"
      aria-rowindex={row + 1}
      aria-colindex={col + 1}
      aria-selected={isFocused}
      tabIndex={tabIndex}
      onFocusCapture={onFocus}
      onKeyDown={handleKeyDown}
      data-row={row}
      data-col={col}
      sx={{
        height: 48,
        width: 140,
        boxSizing: 'border-box',
        borderRight: '0.5px solid lightgrey',
        p: 0,
        position: 'relative',
        outline: 'none',
        caretColor: 'transparent',
        '&:focus, &:focus-visible': { outline: 'none' },
      }}
    >
      {isFocused && (
        <Box
          sx={{
            pointerEvents: 'none',
            position: 'absolute',
            inset: 0,
            border: `2px solid ${theme.palette.primary.main}`,
            borderRadius: 1,
            zIndex: 1,
          }}
        />
      )}
      <Box
        sx={{
          display: 'flex',
          alignItems: 'center',
          gap: 0.5,
          minHeight: 48,
          px: 1,
          boxSizing: 'border-box',
        }}
      >
        {approachLanes.length > 0 && (
          // Drawn like a road seen from above: lanes side by side, split by
          // dashed lane lines
          <Box sx={{ display: 'flex' }}>
            {approachLanes.map((slot, i) => {
              const radius = theme.shape.borderRadius
              const isOn = hasLane(lanes, slot)
              return (
                <Box
                  key={slot}
                  onClick={() => onUpdate(toggleLane(lanes, slot))}
                  sx={{
                    // Widens to fit a long lane number or a named lane
                    minWidth: 22,
                    px: '4px',
                    flexShrink: 0,
                    whiteSpace: 'nowrap',
                    height: 26,
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    fontSize: '11px',
                    cursor: 'pointer',
                    userSelect: 'none',
                    // Same as the Detection Types badges: white text on
                    // every lane, so the fill alone says on or off
                    color: theme.palette.background.default,
                    bgcolor: isOn
                      ? theme.palette.primary.main
                      : theme.palette.grey[400],
                    // A dashed border's dash count is up to the browser, so
                    // the lane line is painted: three 6px dashes, 4px apart
                    ...(i > 0 && {
                      borderLeft: '2px solid transparent',
                      backgroundImage: `repeating-linear-gradient(to bottom, ${theme.palette.background.paper} 0 6px, transparent 6px 10px)`,
                      backgroundOrigin: 'border-box',
                      backgroundSize: '2px 100%',
                      backgroundRepeat: 'no-repeat',
                    }),
                    // The strip's rounded ends, on its outer lanes so the
                    // highlight ring isn't clipped
                    borderTopLeftRadius: i === 0 ? radius : 0,
                    borderBottomLeftRadius: i === 0 ? radius : 0,
                    borderTopRightRadius: i === plusStop - 1 ? radius : 0,
                    borderBottomRightRadius: i === plusStop - 1 ? radius : 0,
                    '&:hover': { filter: 'brightness(0.9)' },
                    ...highlightSx(i),
                  }}
                >
                  {slot}
                </Box>
              )
            })}
          </Box>
        )}
        <Tooltip title="Add a lane">
          <AddIcon
            onClick={onAddLane}
            fontSize="small"
            sx={{
              color: 'text.secondary',
              cursor: 'pointer',
              borderRadius: '50%',
              '&:hover': { color: 'text.primary' },
              ...(highlighted === plusStop && {
                color: 'text.primary',
                ...highlightRing,
              }),
            }}
          />
        </Tooltip>
      </Box>
    </TableCell>
  )
}
