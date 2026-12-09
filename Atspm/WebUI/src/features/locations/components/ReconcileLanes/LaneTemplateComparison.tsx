import type { Location, SearchLocation } from '@/api/config'
import { getLocationFromKey } from '@/api/config/location/location'
import { useLatestVersionOfAllLocations } from '@/features/locations/api'
import { Alert, Autocomplete, Box, TextField, Typography } from '@mui/material'
import { useMemo, useState } from 'react'
import { useQuery } from 'react-query'
function locationLabel(location: SearchLocation) {
  return [
    location.locationIdentifier,
    location.primaryName,
    location.secondaryName,
  ]
    .filter(Boolean)
    .join(' · ')
}

export function useLaneTemplateReference(locationId: number) {
  const [selection, setSelection] = useState<{
    locationId: number
    template: SearchLocation | null
  }>()
  const template =
    selection?.locationId === locationId ? selection.template : null
  const setTemplate = (value: SearchLocation | null) =>
    setSelection({ locationId, template: value })
  const locations = useLatestVersionOfAllLocations({ retry: false })
  const options = useMemo(() => {
    // The new-location editor lets any saved location serve as a template.
    const available = locations.data as unknown as
      | SearchLocation[]
      | { value?: SearchLocation[] }
      | undefined
    return (Array.isArray(available) ? available : (available?.value ?? []))
      .filter((item) => item.id && Number(item.id) !== locationId)
      .sort((a, b) => {
        const templateOrder =
          Number(/\btemplate\b/i.test(locationLabel(b))) -
          Number(/\btemplate\b/i.test(locationLabel(a)))
        return (
          templateOrder ||
          locationLabel(a).localeCompare(locationLabel(b), undefined, {
            numeric: true,
          })
        )
      })
  }, [locationId, locations.data])
  const reference = useQuery(
    ['lane-template-approaches', template?.id],
    async ({ signal }) => {
      const result = (await getLocationFromKey(
        Number(template?.id),
        {
          expand: 'approaches($expand=Detectors)',
        },
        signal
      )) as Location | { value: Location[] }
      const location = 'value' in result ? result.value[0] : result
      if (
        !location ||
        Number(location.id) !== Number(template?.id) ||
        !Array.isArray(location.approaches)
      ) {
        throw new Error('Unexpected template response')
      }
      return location.approaches
    },
    { enabled: !!template?.id, staleTime: 30000, retry: false }
  )
  return { template, setTemplate, options, locations, reference }
}

export default function LaneTemplateComparison({
  picker,
  onChange,
}: {
  picker: ReturnType<typeof useLaneTemplateReference>
  onChange: (location: SearchLocation | null) => void
}) {
  const { template, options, locations, reference } = picker
  return (
    <Box>
      <Autocomplete
        options={options}
        value={template}
        onChange={(_, value) => onChange(value)}
        isOptionEqualToValue={(option, value) => option.id === value.id}
        getOptionLabel={locationLabel}
        loading={locations.isLoading}
        renderInput={(params) => (
          <TextField
            {...params}
            label="Reference template location"
            helperText="Optional. A matching template assignment can support a lane recommendation."
          />
        )}
      />
      {locations.isError && (
        <Alert severity="warning">
          Reference locations could not be loaded.
        </Alert>
      )}
      {template && reference.isLoading && (
        <Typography variant="body2">Loading template detectors…</Typography>
      )}
      {template && reference.isError && (
        <Alert severity="warning">
          The selected template’s detector configuration could not be loaded.
        </Alert>
      )}
    </Box>
  )
}
