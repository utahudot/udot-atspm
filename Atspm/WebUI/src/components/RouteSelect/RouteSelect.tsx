import { ExpandLocationHandler } from '@/features/data/aggregate/handlers/expandLocationHandler'
import SelectLocation from '@/features/locations/components/selectLocation'
import { Location } from '@/features/locations/types'
import AddIcon from '@mui/icons-material/Add'
import {
  Box,
  Button,
  FormControl,
  InputLabel,
  MenuItem,
  Select,
  Skeleton,
} from '@mui/material'
import { useState } from 'react'
import { LocationHandler } from '../handlers/locationHandler'
import { RouteHandler } from '../handlers/routeHandler'
import SelectedLocationsDisplay from './SelectedLocationsDisplay'

type Handler = RouteHandler &
  LocationHandler &
  Partial<ExpandLocationHandler> & {
    // A route or an added location is still on its way.
    locationsLoading?: boolean
  }

interface RouteSelectProps {
  handler: Handler
  hasLocationMap?: boolean
  hasLocationNames?: boolean
}

export const RouteSelect = ({
  handler,
  hasLocationMap,
  hasLocationNames,
}: RouteSelectProps) => {
  const [selectedLocation, setSelectedLocation] = useState<Location | null>(
    null
  )

  const hasRoutes = !!handler.routes?.length
  // With the map, each box fills the card's height, so what sits under the
  // map can use the space left over.
  const fillSx = hasLocationMap
    ? ({ flex: 1, display: 'flex', flexDirection: 'column' } as const)
    : undefined

  return (
    <Box sx={fillSx}>
      {hasRoutes && (
        <FormControl fullWidth sx={{ mb: 2 }}>
          <InputLabel htmlFor="route-select">Route</InputLabel>

          <Select
            label="Route"
            variant="outlined"
            fullWidth
            sx={{ mb: 2 }}
            value={
              handler.routes.find(
                (r) => r.id.toString() === handler.routeId.toString()
              )?.id || ''
            }
            onChange={(e) => handler.changeRouteId(e.target.value as string)}
            inputProps={{ id: 'route-select' }}
          >
            {handler.routes.map(
              (route: { name: string; id: number }, index: number) => {
                return (
                  <MenuItem key={index} value={route.id}>
                    {route.name}
                  </MenuItem>
                )
              }
            )}
          </Select>
        </FormControl>
      )}
      {hasLocationMap && (
        <Box sx={fillSx}>
          {/* Its own height: only the space under the map is shared out. */}
          <Box>
            <SelectLocation
              location={selectedLocation}
              setLocation={setSelectedLocation}
              inputAction={
                <Button
                  variant="contained"
                  color="success"
                  startIcon={<AddIcon />}
                  onClick={() =>
                    selectedLocation && handler.changeLocation(selectedLocation)
                  }
                  sx={{ height: 56, flexShrink: 0, whiteSpace: 'nowrap' }}
                >
                  Add Location
                </Button>
              }
            />
          </Box>
          <SelectedLocationsDisplay
            handler={handler as ExpandLocationHandler}
            loading={handler.locationsLoading}
          />
        </Box>
      )}
      {hasLocationNames && (
        <Skeleton
          sx={{ marginTop: '-10px', paddingBottom: '-150px' }}
          width={396}
          height={400}
        />
      )}
    </Box>
  )
}
