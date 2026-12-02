var nmgr = (CustomNetworkManager)Mirror.NetworkManager.singleton;
nmgr.ServerSwitchRole(Mirror.NetworkServer.localConnection);
return "host body netId now " + Mirror.NetworkServer.localConnection.identity.netId;
