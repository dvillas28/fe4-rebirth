extends SceneTree

func _initialize():
	var output = FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
	output.store_line(Engine.get_license_text())
	for component in Engine.get_copyright_info():
		output.store_line(component.name)
		for part in component.parts:
			output.store_line("\n".join(part.copyright))
			output.store_line(part.license)
	var licenses = Engine.get_license_info()
	for key in licenses:
		output.store_line(key)
		output.store_line(licenses[key])
	output.close()
	quit()
