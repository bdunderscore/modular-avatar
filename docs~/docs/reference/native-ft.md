# Native Facial Tracking

![Component screenshot](native_ft.png)

The `MA Native Facial Tracking` component allows you to configure blendshapes to respond to VRChat's native facial
tracking system.

## When should I use it?

Use Native Facial Tracking when you want to use VRChat's native facial tracking system to drive blendshapes on your avatar.
This can be used not only to directly map facial expressions to a face mesh, but also to drive other blendshapes, such
as animal ear motion.

## When shouldn't I use it?

The MA Native Facial Tracking component currently only supports VRChat avatars. This may change in the future.

# Using the component

The MA Native Facial Tracking component largely mirrors the configuration available on the VRChat Avatar Descriptor.
Reference the [VRChat documentation](https://creators.vrchat.com/avatars/face-tracking/) for more details on what the
settings mean.

Modular Avatar will by default add the facial meshes, blendshape sets, and parameter behaviors to the avatar descriptor.
You can set the "Clear base avatar configuration" option to remove any existing configuration on the avatar descriptor;
Modular Avatar will then replace it with the configuration from MA Native Facial Tracking components configured on the
avatar.

Eye Gaze and Viseme Dampening configuration will leave the base avatar configuration unchanged when "Unset". Otherwise,
they will change the avatar descriptor configuration to match the settings on the MA Native Facial Tracking component.
Likewise, "Use Native Tracking Visemes" and "Use All Tracking Keys" will change the avatar descriptor configuration only
when set.

Modular Avatar also supports a "Descriptor Copy" feature, which lets you copy the entire configuration from the avatar
descriptor to a MA Native Facial Tracking component, or vice versa. This can be used to modularize a pre-existing
configuration. 