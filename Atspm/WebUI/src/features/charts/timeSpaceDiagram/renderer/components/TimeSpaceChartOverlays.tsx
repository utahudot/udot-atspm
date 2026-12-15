import type {
  GreenStartInfoButton,
  LocationToggleButton,
  OffsetResetButton,
} from '@/features/charts/timeSpaceDiagram/renderer/utils/timeSpaceChartGeometry'
import {
  getStickyAxisBackground,
  getStickyTopAxisHeight,
  STICKY_AXIS_LABEL_TEXT_STYLE,
  STICKY_BOTTOM_AXIS_HEIGHT,
  STICKY_BOTTOM_AXIS_LABEL_OVERFLOW,
  STICKY_BOTTOM_LABEL_TOP,
  STICKY_BOTTOM_PANEL_BOTTOM,
  type StickyBottomAxis,
  type StickyTopAxis,
} from '@/features/charts/timeSpaceDiagram/renderer/utils/timeSpaceStickyAxes'
import VisibilityIcon from '@mui/icons-material/Visibility'
import VisibilityOffIcon from '@mui/icons-material/VisibilityOff'
import {
  Box,
  IconButton,
  Paper,
  Popper,
  Tooltip,
  Typography,
} from '@mui/material'
import type { ECharts, EChartsOption } from 'echarts'
import { useEffect, useId, useRef, useState, type RefObject } from 'react'
import CloseIcon from '@mui/icons-material/Close'
import InfoOutlinedIcon from '@mui/icons-material/InfoOutlined'
import {
  getGreenStartRows,
  TIME_SPACE_AVERAGE_CARD_LAYOUT,
} from '../../core/labels/timeSpaceLocationCards'
import { CHART_CONTENT_PADDING } from '../utils/timeSpaceChartLayout'
import { getDirectionAccentColor } from '@/features/locations/utils/directionAccent'

const LOCATION_TOGGLE_ICON_SIZE = 18

type TimeSpaceLocationToggleOverlayProps = {
  buttons: LocationToggleButton[]
  ignoredLocations: string[]
  onToggleIgnoredLocation?: (location: string) => void
}

type TimeSpaceOffsetResetOverlayProps = {
  buttons: OffsetResetButton[]
  chart: ECharts | null
}

type TimeSpaceStickyTopAxisOverlayProps = {
  contentPadding: number
  headerHeight: number
  stickyTopAxis: StickyTopAxis | null
}

type TimeSpaceStickyBottomAxisOverlayProps = {
  contentPadding: number
  showStickyPhaseFooterLabels: boolean
  stickyBottomAxis: StickyBottomAxis | null
  stickyBottomAxisOption: EChartsOption | null
  stickyBottomAxisRef: RefObject<HTMLDivElement | null>
  stickyPhaseFooterLabelPositions:
    | {
        primary: number
        opposing: number
      }
    | null
}

export function TimeSpaceLocationToggleOverlay({
  buttons,
  ignoredLocations,
  onToggleIgnoredLocation,
}: TimeSpaceLocationToggleOverlayProps) {
  if (buttons.length === 0 || !onToggleIgnoredLocation) {
    return null
  }

  return (
    <div
      style={{
        position: 'absolute',
        inset: 0,
        pointerEvents: 'none',
      }}
    >
      {buttons.map((button) => {
        const isIgnored = ignoredLocations.includes(button.location)
        const title = isIgnored
          ? `Show location ${button.location}`
          : `Ignore location ${button.location}`

        return (
          <Tooltip key={button.location} title={title} placement="top">
            <IconButton
              size="small"
              onClick={() => onToggleIgnoredLocation(button.location)}
              sx={{
                pointerEvents: 'auto',
                position: 'absolute',
                left: `${button.left}px`,
                top: `${button.top}px`,
                p: 0,
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                color: isIgnored ? '#6B7280' : '#1F2937',
                '&:hover': {
                  backgroundColor: 'rgba(15, 23, 42, 0.08)',
                },
              }}
            >
              {isIgnored ? (
                <VisibilityOffIcon
                  sx={{
                    fontSize: `${LOCATION_TOGGLE_ICON_SIZE}px`,
                  }}
                />
              ) : (
                <VisibilityIcon
                  sx={{
                    fontSize: `${LOCATION_TOGGLE_ICON_SIZE}px`,
                  }}
                />
              )}
            </IconButton>
          </Tooltip>
        )
      })}
    </div>
  )
}

export function TimeSpaceOffsetResetOverlay({
  buttons,
  chart,
}: TimeSpaceOffsetResetOverlayProps) {
  const activeButtons = buttons.filter((button) => button.active)

  if (activeButtons.length === 0) {
    return null
  }

  return (
    <div
      style={{
        position: 'absolute',
        inset: 0,
        pointerEvents: 'none',
        zIndex: 3,
      }}
    >
      {activeButtons.map((button) => (
        <Tooltip
          key={`offset-reset-${button.location}`}
          title="double click to reset"
          disableInteractive
          placement="top"
          enterDelay={0}
          PopperProps={{
            modifiers: [
              {
                name: 'offset',
                options: {
                  offset: [0, -10],
                },
              },
            ],
          }}
        >
          <Box
            component="button"
            type="button"
            onDoubleClick={(event) => {
              event.preventDefault()
              event.stopPropagation()

              if (!button.active) {
                return
              }

              const zr = chart?.getZr() as
                | {
                    handler?: {
                      dispatch: (
                        eventName: 'dblclick',
                        eventArgs?: { zrX: number; zrY: number }
                      ) => void
                    }
                  }
                | undefined

              zr?.handler?.dispatch('dblclick', {
                zrX: button.left + button.width / 2,
                zrY: button.top + button.height / 2,
              })
            }}
            role="button"
            sx={{
              pointerEvents: 'auto',
              position: 'absolute',
              left: `${button.left + CHART_CONTENT_PADDING}px`,
              top: `${button.top + CHART_CONTENT_PADDING}px`,
              width: `${button.width}px`,
              height: `${button.height}px`,
              display: 'block',
              p: 0,
              m: 0,
              border: 0,
              backgroundColor: 'transparent',
              cursor: 'pointer',
              '&:hover': {
                backgroundColor: 'rgba(15, 23, 42, 0.04)',
              },
            }}
            aria-label="double click to reset"
          />
        </Tooltip>
      ))}
    </div>
  )
}

export function TimeSpaceStickyTopAxisOverlay({
  contentPadding,
  headerHeight,
  stickyTopAxis,
}: TimeSpaceStickyTopAxisOverlayProps) {
  if (!stickyTopAxis) {
    return null
  }

  const stickyTopAxisHeight = getStickyTopAxisHeight()

  return (
    <Box
      sx={{
        position: 'sticky',
        top: `${headerHeight}px`,
        zIndex: 4,
        height: `${stickyTopAxisHeight}px`,
        marginBottom: `-${stickyTopAxisHeight}px`,
        pointerEvents: 'none',
        px: `${contentPadding}px`,
        boxSizing: 'border-box',
        background: getStickyAxisBackground('top'),
      }}
    >
      <Box
        sx={{
          position: 'relative',
          width: '100%',
          height: '100%',
          overflow: 'visible',
        }}
      >
        {stickyTopAxis.label ? (
          <Typography
            variant="caption"
            sx={{
              position: 'absolute',
              top: 10,
              left: `${Math.max(0, stickyTopAxis.axisStart - 12)}px`,
              transform: 'translateX(-100%)',
              maxWidth: `${Math.max(0, stickyTopAxis.axisStart - 20)}px`,
              color: 'text.secondary',
              fontSize: '0.78rem',
              fontWeight: 500,
              lineHeight: 1,
              whiteSpace: 'nowrap',
              textAlign: 'right',
            }}
          >
            {stickyTopAxis.label}
          </Typography>
        ) : null}
        <Box
          sx={{
            position: 'absolute',
            left: `${stickyTopAxis.axisStart}px`,
            width: `${Math.max(
              0,
              stickyTopAxis.axisEnd - stickyTopAxis.axisStart
            )}px`,
            top: 30,
            borderTop: '2px solid #6B7280',
          }}
        />
        {stickyTopAxis.ticks.map((tick) => (
          <Box
            key={tick.value}
            sx={{
              position: 'absolute',
              left: `${tick.left}px`,
              top: 8,
              transform: 'translateX(-50%)',
              textAlign: 'center',
            }}
          >
            <Typography
              variant="caption"
              sx={{
                display: 'block',
                color: 'text.primary',
                fontSize: '0.72rem',
                lineHeight: 1,
                whiteSpace: 'nowrap',
              }}
            >
              {tick.label}
            </Typography>
            <Box
              sx={{
                width: '1px',
                height: '8px',
                mt: '2px',
                mx: 'auto',
                bgcolor: '#6B7280',
              }}
            />
          </Box>
        ))}
      </Box>
    </Box>
  )
}

export function TimeSpaceStickyBottomAxisOverlay({
  contentPadding,
  showStickyPhaseFooterLabels,
  stickyBottomAxis,
  stickyBottomAxisOption,
  stickyBottomAxisRef,
  stickyPhaseFooterLabelPositions,
}: TimeSpaceStickyBottomAxisOverlayProps) {
  if (!stickyBottomAxisOption || !stickyBottomAxis) {
    return null
  }

  return (
    <Box
      sx={{
        position: 'sticky',
        bottom: `${STICKY_BOTTOM_PANEL_BOTTOM}px`,
        zIndex: 4,
        height: `${STICKY_BOTTOM_AXIS_HEIGHT}px`,
        marginTop: `-${STICKY_BOTTOM_AXIS_HEIGHT}px`,
        pointerEvents: 'none',
        px: `${contentPadding}px`,
        boxSizing: 'border-box',
      }}
    >
      <Box sx={{ position: 'relative', width: '100%', height: '100%' }}>
        <Box
          sx={{
            position: 'absolute',
            top: 0,
            bottom: 0,
            left: 0,
            right: 0,
            background: getStickyAxisBackground('bottom'),
          }}
        />
        {stickyBottomAxis.label ? (
          <Typography
            variant="caption"
            sx={{
              position: 'absolute',
              top: STICKY_BOTTOM_LABEL_TOP,
              left: `${Math.max(0, stickyBottomAxis.axisStart - 24)}px`,
              transform: 'translateX(-100%)',
              maxWidth: `${Math.max(0, stickyBottomAxis.axisStart - 26)}px`,
              ...STICKY_AXIS_LABEL_TEXT_STYLE,
              textAlign: 'right',
            }}
          >
            {stickyBottomAxis.label}
          </Typography>
        ) : null}
        {showStickyPhaseFooterLabels && stickyPhaseFooterLabelPositions ? (
          <>
            <Typography
              variant="caption"
              sx={{
                position: 'absolute',
                top: STICKY_BOTTOM_LABEL_TOP,
                left: `${stickyPhaseFooterLabelPositions.primary}px`,
                transform: 'translateX(-50%)',
                ...STICKY_AXIS_LABEL_TEXT_STYLE,
                textAlign: 'center',
              }}
            >
              primary
            </Typography>
            <Typography
              variant="caption"
              sx={{
                position: 'absolute',
                top: STICKY_BOTTOM_LABEL_TOP,
                left: `${stickyPhaseFooterLabelPositions.opposing}px`,
                transform: 'translateX(-50%)',
                ...STICKY_AXIS_LABEL_TEXT_STYLE,
                textAlign: 'center',
              }}
            >
              opposing
            </Typography>
          </>
        ) : null}
        <Box
          sx={{
            position: 'absolute',
            top: 0,
            bottom: 0,
            left: `${stickyBottomAxis.axisStart - STICKY_BOTTOM_AXIS_LABEL_OVERFLOW}px`,
            width: `${
              Math.max(0, stickyBottomAxis.axisEnd - stickyBottomAxis.axisStart) +
              STICKY_BOTTOM_AXIS_LABEL_OVERFLOW * 2
            }px`,
            pointerEvents: 'none',
          }}
        >
          <Box
            ref={stickyBottomAxisRef}
            sx={{
              position: 'absolute',
              inset: 0,
              pointerEvents: 'auto',
            }}
          />
        </Box>
      </Box>
    </Box>
  )
}

type TimeSpaceGreenStartOverlayProps = {
  buttons: GreenStartInfoButton[]
  containerRef: RefObject<HTMLDivElement | null>
}

export function TimeSpaceGreenStartOverlay({ buttons, containerRef }: TimeSpaceGreenStartOverlayProps) {
  const popupId = useId()
  const [anchor, setAnchor] = useState<HTMLButtonElement | null>(null)
  const [activeLocation, setActiveLocation] = useState<string | null>(null)
  const [pinnedLocation, setPinnedLocation] = useState<string | null>(null)
  const popupRef = useRef<HTMLDivElement>(null)
  const closeTimer = useRef<ReturnType<typeof setTimeout> | null>(null)
  const details = buttons.find((button) => button.location === activeLocation)

  const cancelClose = () => {
    if (closeTimer.current != null) clearTimeout(closeTimer.current)
  }
  const close = () => {
    cancelClose()
    setActiveLocation(null)
    setPinnedLocation(null)
  }
  const scheduleClose = () => {
    cancelClose()
    if (pinnedLocation == null) closeTimer.current = setTimeout(close, 150)
  }
  const show = (element: HTMLButtonElement, location: string) => {
    cancelClose()
    if (pinnedLocation != null && pinnedLocation !== location) return
    setAnchor(element)
    setActiveLocation(location)
  }

  useEffect(
    () => () => {
      if (closeTimer.current != null) clearTimeout(closeTimer.current)
    },
    []
  )
  useEffect(() => {
    if (!details) {
      setActiveLocation(null)
      setPinnedLocation(null)
      return
    }
    const handleOutside = (event: PointerEvent) => {
      if (
        event.target instanceof Node &&
        !anchor?.contains(event.target) &&
        !popupRef.current?.contains(event.target)
      ) {
        setActiveLocation(null)
        setPinnedLocation(null)
      }
    }
    const handleEscape = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      event.stopPropagation()
      anchor?.focus()
      setActiveLocation(null)
      setPinnedLocation(null)
    }
    document.addEventListener('pointerdown', handleOutside)
    document.addEventListener('keydown', handleEscape, true)
    return () => {
      document.removeEventListener('pointerdown', handleOutside)
      document.removeEventListener('keydown', handleEscape, true)
    }
  }, [anchor, details])

  return (
    <>
      <Box
        sx={{
          position: 'absolute',
          inset: 0,
          pointerEvents: 'none',
          zIndex: 2,
        }}
      >
        {buttons.map((button) => (
          <IconButton
            key={button.location}
            aria-label={`Show green start calculation for location ${button.location}`}
            aria-haspopup="dialog"
            aria-expanded={activeLocation === button.location}
            aria-controls={
              activeLocation === button.location ? popupId : undefined
            }
            onMouseEnter={(event) => show(event.currentTarget, button.location)}
            onMouseLeave={scheduleClose}
            onFocus={(event) => show(event.currentTarget, button.location)}
            onBlur={scheduleClose}
            onClick={(event) => {
              if (pinnedLocation === button.location) close()
              else {
                cancelClose()
                setAnchor(event.currentTarget)
                setActiveLocation(button.location)
                setPinnedLocation(button.location)
              }
            }}
            sx={{
              position: 'absolute',
              left: button.left,
              top: button.top,
              width: TIME_SPACE_AVERAGE_CARD_LAYOUT.infoButtonSize,
              height: TIME_SPACE_AVERAGE_CARD_LAYOUT.infoButtonSize,
              p: 0,
              color: '#64748B',
              pointerEvents: 'auto',
              '&:hover, &:focus-visible': {
                color: '#2563EB',
                bgcolor: '#EFF6FF',
              },
            }}
          >
            <InfoOutlinedIcon sx={{ fontSize: 15 }} />
          </IconButton>
        ))}
      </Box>
      <Popper
        open={Boolean(details && anchor)}
        anchorEl={anchor}
        container={() => containerRef.current}
        placement="right-start"
        popperOptions={{ strategy: 'fixed' }}
        modifiers={[
          { name: 'offset', options: { offset: [0, 12] } },
          { name: 'flip', options: { padding: 12 } },
          { name: 'preventOverflow', options: { padding: 12 } },
        ]}
        sx={{
          zIndex: 6,
          maxWidth: 'calc(100vw - 24px)',
        }}
      >
        {details && (
          <Paper
            id={popupId}
            ref={popupRef}
            role="dialog"
            aria-label={`Green start calculation for location ${details.location}`}
            onMouseEnter={cancelClose}
            onMouseLeave={scheduleClose}
            onFocus={cancelClose}
            onBlur={(event) => {
              if (
                !event.currentTarget.contains(
                  event.relatedTarget as Node | null
                )
              )
                scheduleClose()
            }}
            elevation={0}
            sx={{
              width: 'max-content',
              maxWidth: '100%',
              maxHeight: 'calc(100vh - 24px)',
              overflow: 'auto',
              p: 2,
              borderRadius: 2,
              border: '1px solid #CBD5E1',
              boxShadow: '0 8px 28px rgba(15,23,42,0.16)',
              bgcolor: '#FFFFFF',
              color: '#0F172A',
            }}
          >
            <Box
              sx={{
                display: 'flex',
                alignItems: 'flex-start',
                justifyContent: 'space-between',
                gap: 2,
                mb: 1.5,
              }}
            >
              <Box>
                <Typography sx={{ fontSize: 13, fontWeight: 700 }}>
                  Green start calculation
                </Typography>
                <Typography sx={{ fontSize: 11, color: '#64748B' }}>
                  Location {details.location} · seconds from chart start
                </Typography>
              </Box>
              <IconButton
                size="small"
                aria-label="Close green start calculation"
                onClick={() => {
                  anchor?.focus()
                  close()
                }}
                sx={{ p: 0.25 }}
              >
                <CloseIcon sx={{ fontSize: 16 }} />
              </IconButton>
            </Box>
            <Box
              component="table"
              sx={{
                width: '100%',
                borderCollapse: 'collapse',
                fontSize: 12,
                fontVariantNumeric: 'tabular-nums',
                '& th, & td': { px: 1, py: 0.75 },
                '& th:first-of-type': { pl: 0 },
                '& td': { textAlign: 'right', whiteSpace: 'nowrap' },
              }}
            >
              <thead>
                <tr>
                  <th scope="col" />
                  <>
                    {details.phases.map((phase, index) => (
                      <Box
                        component="th"
                        scope="col"
                        key={index}
                        sx={{
                          textAlign: 'right',
                          color: getDirectionAccentColor(phase.direction),
                          fontSize: 11,
                        }}
                      >
                        {phase.direction} · P{phase.phaseNumber}
                      </Box>
                    ))}
                  </>
                </tr>
              </thead>
              <tbody>
                {getGreenStartRows(
                  details.phases,
                  details.greenStarts,
                  details.userShift
                ).map((row, index, rows) => {
                  const isTotal = index === rows.length - 1
                  return (
                    <Box
                      component="tr"
                      key={row.label}
                      sx={
                        isTotal
                          ? {
                              borderTop: '1px solid #E2E8F0',
                              fontWeight: 700,
                              bgcolor: '#F8FAFC',
                            }
                          : undefined
                      }
                    >
                      <Box
                        component="th"
                        scope="row"
                        sx={{
                          textAlign: 'left',
                          fontWeight: isTotal ? 700 : 400,
                          color: isTotal ? 'inherit' : '#475569',
                        }}
                      >
                        {row.label}
                      </Box>
                      {row.values.map((value, phaseIndex) => (
                        <td
                          key={phaseIndex}
                          style={{ color: getDirectionAccentColor(details.phases[phaseIndex].direction) }}
                        >
                          {value}
                        </td>
                      ))}
                    </Box>
                  )
                })}
              </tbody>
            </Box>
          </Paper>
        )}
      </Popper>
    </>
  )
}
