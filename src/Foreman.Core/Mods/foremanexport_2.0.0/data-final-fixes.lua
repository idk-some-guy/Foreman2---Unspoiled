local figures = {}
for name, prototype in pairs(data.raw['roboport'] or {}) do
	local entry = {}
	local ok, joules = pcall(function() return (util.parse_energy(prototype.charging_energy)) end)
	if ok and joules then entry.charging_watts = math.floor(joules * 60 * 1000000 + 0.5) / 1000000 end
	local ok2, count = pcall(function() return prototype.charging_station_count or #prototype.charging_offsets end)
	if ok2 then entry.charging_station_count = count end
	figures[name] = entry
end

data:extend({{type = 'mod-data', name = 'foremanexport-roboports', data = figures}})
