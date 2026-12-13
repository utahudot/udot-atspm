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

export function useReconciliationTemplate(locationId?: number) {
  const [selection, setSelection] = useState<{
    locationId?: number
    template: SearchLocation | null
  }>()
  const template =
    selection && selection.locationId === locationId ? selection.template : null
  const setTemplate = (value: SearchLocation | null) =>
    setSelection({ locationId, template: value })
  const locations = useLatestVersionOfAllLocations({ retry: false, enabled: locationId != null })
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
    ['reconciliation-template-approaches', template?.id],
    async ({ signal }) => {
      const result = (await getLocationFromKey(
        Number(template?.id),
        {
          expand: 'approaches($expand=Detectors($expand=DetectionTypes))',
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

export default function ReconciliationTemplatePicker({
  picker,
  disabled,
}: {
  picker: ReturnType<typeof useReconciliationTemplate>
  disabled: boolean
}) {
  const { template, setTemplate, options, locations, reference } = picker
  return (
    <Box sx={{ width: { xs: '100%', sm: 380 }, maxWidth: '100%' }}>
      <Autocomplete
        size="small"
        disabled={disabled}
        options={options}
        value={template}
        onChange={(_, value) => setTemplate(value)}
        isOptionEqualToValue={(option, value) => option.id === value.id}
        getOptionLabel={locationLabel}
        loading={locations.isLoading}
        renderInput={(params) => (
          <TextField
            {...params}
            label="Reference template location"
            helperText="Optional. Suggests matching assignments in Approaches and Lanes."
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
