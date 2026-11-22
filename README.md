# About the project
Jammer Core is a specialized Layer 3 network tunneling solution written from scratch in C#. 
It allows you to create an encrypted tunnel between a local computer and a remote exit node to bypass deep packet inspection (DPI) and network restrictions.

## Technical architecture
The project implements the classic TUN-to-TCP tunneling model:
- Incoming traffic (local): Captures raw IPv4 datagrams from a virtual network interface (WinTun on Windows)
- Conversion: encapsulates datagrams in a transport protocol with custom framing
- Encryption: Applies the ECDH+AES cryptographic layer to encrypt each packet
- Transmission: relays encrypted data over TCP to a remote exit node (UDP transport protocol is under development)
- Outgoing traffic (remote): decapsulates and decrypts traffic at the exit node


---


## Implemented functions
- Layer 3 tunneling: works at the IP layer, supports TCP (IPv4) protocols
- Integration with WinTun, using wintun.dll from WireGuard to create a network adapter
- Integration with LinuxTun, using P/Invoke to invoke libc code, to create a network adapter
- Framing packages to ensure proper delivery sequence
- Using ECDH cryptographic algorithms to create a shared key, and AES to encrypt data packets
- WinRoute and LinuxRoute to create routing rules for all traffic through the Tun interface
- Multi-client support, multiple clients on one server (up to 254 simultaneous connections)
- Convenient deployment of the protocol server infrastructure, in just a few clicks
- Creation of connection links, such as jammer://
- Optimization of connection speed and stability (using BBR, disabling the Nagle algorithm) 


---


## Planned
- Remove unnecessary memory allocations by switching to Span<T> and Memory<T> (with BenchmarkDotNet measurements before and after)
- JammerLink integration into the client side
- Server public key in the link (`jammer://name@ip:port?key=...`) to authenticate the server
- QR code generation for jammer:// links
- Adding UDP transport
- Creation of a single common class for client connection
- Try to change the cryptographic primitives to ChaCha20-Poly1305
- Adding TLS mimicry
- Automatic reconnection with exponential backoff
- Connection statistics: bytes sent/received, current speed, ping to the server
- Server configuration via command-line arguments or a config file

---

# Current architecture

<img width="819" height="1011" alt="image" src="https://github.com/user-attachments/assets/1f8b491c-5cc3-43f9-9759-0a8743a2992a" />


<img width="818" height="1095" alt="image" src="https://github.com/user-attachments/assets/1f890347-f3d0-4c56-ab9f-11a222822553" />
